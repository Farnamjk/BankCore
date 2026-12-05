# Multi-stage build: SDK builds the API, ASP.NET runtime runs it.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY BankCore.sln ./
COPY src/BankCore.Domain/BankCore.Domain.csproj src/BankCore.Domain/
COPY src/BankCore.Application/BankCore.Application.csproj src/BankCore.Application/
COPY src/BankCore.Infrastructure/BankCore.Infrastructure.csproj src/BankCore.Infrastructure/
COPY src/BankCore.Api/BankCore.Api.csproj src/BankCore.Api/
RUN dotnet restore
COPY src/ src/
COPY tests/ tests/
RUN dotnet build -c Release --no-restore
RUN dotnet test tests/BankCore.Tests/BankCore.Tests.csproj -c Release --no-build
RUN dotnet publish src/BankCore.Api/BankCore.Api.csproj -c Release --no-build -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# SQLite file lives next to the exe (bank.db); override with
# Database__Provider=SqlServer to use the sqlserver service below.
ENV ASPNETCORE_URLS=http://+:5000
EXPOSE 5000
ENTRYPOINT ["dotnet", "BankCore.Api.dll"]
