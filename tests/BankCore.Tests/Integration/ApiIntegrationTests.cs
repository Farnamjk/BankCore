using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BankCore.Infrastructure.Persistence;

namespace BankCore.Tests.Integration;

/// <summary>
/// The real app, but with its database swapped for a throwaway SQLite file
/// so integration tests never touch the demo bank.db. Also caches one admin
/// login so the auth rate limiter (5/min) is never tripped by the tests.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"bc-test-{Guid.NewGuid():N}.db");
    private string? _adminToken;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null)
                services.Remove(descriptor);

            services.AddDbContext<AppDbContext>((sp, options) =>
            {
                options.UseSqlite($"Data Source={_dbPath}");
                options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
            });
        });
    }

    public async Task<string> GetAdminTokenAsync(HttpClient client)
    {
        if (_adminToken is not null)
            return _adminToken;

        await _tokenLock.WaitAsync();
        try
        {
            if (_adminToken is not null)
                return _adminToken;

            using var login = await client.PostAsJsonAsync("/api/auth/login", new
            {
                email = "admin@bankcore.local",
                password = "Admin123!"
            });
            login.EnsureSuccessStatusCode();
            var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            _adminToken = doc.RootElement.GetProperty("token").GetString()!;
            return _adminToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }
}

public class ApiIntegrationTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public ApiIntegrationTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient(); // never gets an Authorization header
    }

    /// <summary>A fresh client authenticated as the seeded admin.</summary>
    private async Task<HttpClient> AdminClientAsync()
    {
        var token = await _factory.GetAdminTokenAsync(_client);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task FullDemoFlow_Register_Login_CreateAccount_Deposit_Transfer_Balances()
    {
        var admin = await AdminClientAsync();

        // 1. Create a customer.
        var customer = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/customers", new
        {
            fullName = "Demo User",
            email = $"demo-{Guid.NewGuid():N}@example.com",
            phone = "555-0199"
        }));
        var customerId = customer.GetProperty("id").GetInt32();

        // 2. Open a checking account with a 1000.00 opening deposit.
        var accountA = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/accounts", new
        {
            customerId,
            type = "Checking",
            annualInterestRate = 0,
            initialDeposit = 1000
        }));
        var accountAId = accountA.GetProperty("id").GetInt32();
        Assert.Equal(1000m, accountA.GetProperty("balance").GetDecimal());

        // 3. Open a savings account with a 500.00 opening deposit.
        var accountB = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/accounts", new
        {
            customerId,
            type = "Savings",
            annualInterestRate = 0.025,
            initialDeposit = 500
        }));
        var accountBId = accountB.GetProperty("id").GetInt32();

        // 4. Deposit 100.00 into A.
        var deposit = await ReadJsonAsync(await admin.PostAsJsonAsync(
            $"/api/accounts/{accountAId}/deposit", new { amount = 100, description = "Paycheck" }));
        Assert.Equal(1100m, deposit.GetProperty("balanceAfter").GetDecimal());

        // 5. Transfer 200.00 from A to B (atomic).
        var transfer = await ReadJsonAsync(await admin.PostAsJsonAsync(
            "/api/transactions/transfer", new
            {
                fromAccountId = accountAId,
                toAccountId = accountBId,
                amount = 200,
                description = "Move to savings"
            }));
        Assert.Equal(900m, transfer.GetProperty("debit").GetProperty("balanceAfter").GetDecimal());
        Assert.Equal(700m, transfer.GetProperty("credit").GetProperty("balanceAfter").GetDecimal());

        // 6. Balances are exactly right.
        var afterA = await ReadJsonAsync(await admin.GetAsync($"/api/accounts/{accountAId}"));
        var afterB = await ReadJsonAsync(await admin.GetAsync($"/api/accounts/{accountBId}"));
        Assert.Equal(900m, afterA.GetProperty("balance").GetDecimal());
        Assert.Equal(700m, afterB.GetProperty("balance").GetDecimal());

        // 7. Withdrawing more than the balance is rejected with 400 + a precise message.
        using var overdraw = await admin.PostAsJsonAsync(
            $"/api/accounts/{accountAId}/withdraw", new { amount = 9999 });
        Assert.Equal(HttpStatusCode.BadRequest, overdraw.StatusCode);
        var problem = JsonDocument.Parse(await overdraw.Content.ReadAsStringAsync()).RootElement;
        Assert.Contains("Insufficient funds", problem.GetProperty("detail").GetString());
        Assert.Contains("9999.00", problem.GetProperty("detail").GetString());

        // 8. The Dapper statement for A shows the 3 real movements (opening
        // deposit, paycheck deposit, transfer out) — the rejected withdrawal wrote nothing.
        var statement = await ReadJsonAsync(await admin.GetAsync($"/api/reports/accounts/{accountAId}/statement"));
        Assert.Equal(3, statement.GetArrayLength());
        Assert.Equal(900m, statement[0].GetProperty("balanceAfter").GetDecimal());
    }

    [Fact]
    public async Task SeededStatement_ReturnsThreeRowsForSaraChecking()
    {
        var admin = await AdminClientAsync();

        // Sara's seeded checking account (1000000001): deposit, withdrawal, transfer-in.
        var accounts = await ReadJsonAsync(await admin.GetAsync("/api/accounts?search=1000000001"));
        var saraCheckingId = accounts.GetProperty("items")[0].GetProperty("id").GetInt32();

        var statement = await ReadJsonAsync(await admin.GetAsync($"/api/reports/accounts/{saraCheckingId}/statement"));
        Assert.Equal(3, statement.GetArrayLength());
        Assert.Equal(4250m, statement[0].GetProperty("balanceAfter").GetDecimal());
        Assert.Equal("TransferIn", statement[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task Summary_ReturnsBankWideTotals()
    {
        var admin = await AdminClientAsync();

        var summary = await ReadJsonAsync(await admin.GetAsync("/api/reports/summary"));
        Assert.True(summary.GetProperty("totalCustomers").GetInt32() >= 2);
        Assert.True(summary.GetProperty("totalAccounts").GetInt32() >= 4);
        Assert.True(summary.GetProperty("totalBalance").GetDecimal() > 40000m);
        Assert.True(summary.GetProperty("totalDeposits").GetDecimal() > 0);
    }

    [Fact]
    public async Task InterestRunEndpoint_EnqueuesJob_AndSavingsBalanceGrows()
    {
        var admin = await AdminClientAsync();

        var accounts = await ReadJsonAsync(await admin.GetAsync("/api/accounts?search=1000000002"));
        var saraSavingsId = accounts.GetProperty("items")[0].GetProperty("id").GetInt32();
        var before = accounts.GetProperty("items")[0].GetProperty("balance").GetDecimal();

        using var run = await admin.PostAsync("/api/admin/jobs/run-interest", null);
        Assert.Equal(HttpStatusCode.Accepted, run.StatusCode);

        // The Hangfire job runs in the background; poll until the balance grows.
        decimal after = before;
        for (var i = 0; i < 40; i++)
        {
            await Task.Delay(250);
            var current = await ReadJsonAsync(await admin.GetAsync($"/api/accounts/{saraSavingsId}"));
            after = current.GetProperty("balance").GetDecimal();
            if (after > before)
                break;
        }

        Assert.True(after > before, $"Savings balance did not grow after interest run ({before} -> {after}).");
    }

    [Fact]
    public async Task AuditLog_RecordsAccountBalanceChanges()
    {
        var admin = await AdminClientAsync();

        // Make a balance change first (fresh account, so the audit rows are ours).
        var customer = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/customers", new
        {
            fullName = "Audit User",
            email = $"audit-{Guid.NewGuid():N}@example.com",
            phone = "555-0188"
        }));
        var account = await ReadJsonAsync(await admin.PostAsJsonAsync("/api/accounts", new
        {
            customerId = customer.GetProperty("id").GetInt32(),
            type = "Checking",
            annualInterestRate = 0,
            initialDeposit = 50
        }));
        var accountId = account.GetProperty("id").GetInt32();
        await ReadJsonAsync(await admin.PostAsJsonAsync($"/api/accounts/{accountId}/deposit", new { amount = 25 }));

        var audit = await ReadJsonAsync(await admin.GetAsync("/api/audit?entityName=Account&pageSize=100"));
        var rows = audit.GetProperty("items").EnumerateArray()
            .Where(r => r.GetProperty("entityId").GetInt32() == accountId)
            .ToList();
        Assert.NotEmpty(rows);
        Assert.Contains(rows, r => r.GetProperty("action").GetString() == "Created");
        Assert.Contains(rows, r => r.GetProperty("action").GetString() == "Updated");
    }

    [Fact]
    public async Task Unauthenticated_GetAccounts_Returns401()
    {
        using var response = await _client.GetAsync("/api/accounts");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CustomerRole_Write_Returns403()
    {
        using var login = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "user@bankcore.local",
            password = "User123!"
        });
        login.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("token").GetString()!;

        var customerClient = _factory.CreateClient();
        customerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var create = await customerClient.PostAsJsonAsync("/api/accounts", new
        {
            customerId = 1,
            type = "Checking",
            annualInterestRate = 0,
            initialDeposit = 0
        });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
    }

    [Fact]
    public async Task Register_ReturnsToken()
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email = $"reg-{Guid.NewGuid():N}@example.com",
            password = "Secret123"
        });
        var body = await ReadJsonAsync(response);
        Assert.NotNull(body.GetProperty("token").GetString());
        Assert.Equal("Customer", body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task HealthEndpoints_ReturnHealthy()
    {
        using var live = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Contains("Healthy", await live.Content.ReadAsStringAsync());

        using var ready = await _client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Contains("Healthy", await ready.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SwaggerJson_ReturnsOpenApi301()
    {
        // The swagger.json middleware rewrites 3.0.4 -> 3.0.1: Swagger UI
        // 5.17 rejects 3.0.4, so this is the regression test for the
        // StoreManager bug (never ship a Swagger UI that cannot render).
        using var response = await _client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();
        var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("3.0.1", doc.RootElement.GetProperty("openapi").GetString());
        // Controller routes keep their casing: /api/Accounts (same as StoreManager's /api/Products).
        Assert.True(doc.RootElement.GetProperty("paths").TryGetProperty("/api/Accounts", out _));
    }

    [Fact]
    public async Task VersionedRoute_Works()
    {
        var admin = await AdminClientAsync();

        var unversioned = await ReadJsonAsync(await admin.GetAsync("/api/accounts?pageSize=1"));
        var versioned = await ReadJsonAsync(await admin.GetAsync("/api/v1/accounts?pageSize=1"));
        Assert.Equal(
            unversioned.GetProperty("totalCount").GetInt32(),
            versioned.GetProperty("totalCount").GetInt32());
    }
}
