using System.ComponentModel.DataAnnotations;
using BankCore.Domain.Entities;

namespace BankCore.Application.DTOs;

public record AccountReadDto(
    int Id,
    string AccountNumber,
    int CustomerId,
    string? CustomerName,
    string Type,
    string Currency,
    decimal Balance,
    decimal AnnualInterestRate,
    DateTime CreatedAt,
    byte[]? RowVersion);

public record CreateAccountDto(
    [Required] int CustomerId,
    [Required] AccountType Type,
    [Range(0, 1)] decimal AnnualInterestRate,
    [Range(0, 1_000_000)] decimal InitialDeposit);

public record UpdateAccountDto(
    [Range(0, 1)] decimal AnnualInterestRate,
    byte[]? RowVersion = null);

/// <summary>Money in. Amount must be positive; a deposit never fails on balance.</summary>
public record DepositDto(
    [Range(0.01, 1_000_000)] decimal Amount,
    [StringLength(200)] string? Description);

/// <summary>Money out. Fails with 400 when the amount exceeds the balance.</summary>
public record WithdrawDto(
    [Range(0.01, 1_000_000)] decimal Amount,
    [StringLength(200)] string? Description,
    byte[]? RowVersion = null);

/// <summary>
/// Move money between two accounts. Atomic: both legs post together or
/// neither does. Same-account transfers and over-balance transfers are
/// rejected with 400 before anything is written.
/// </summary>
public record TransferDto(
    [Required] int FromAccountId,
    [Required] int ToAccountId,
    [Range(0.01, 1_000_000)] decimal Amount,
    [StringLength(200)] string? Description,
    byte[]? RowVersion = null);
