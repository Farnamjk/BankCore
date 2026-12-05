namespace BankCore.Domain.Entities;

/// <summary>Checking = everyday money, no interest. Savings = earns daily interest.</summary>
public enum AccountType
{
    Checking,
    Savings
}

/// <summary>
/// Every money movement on an account is one Transaction row. Amount is
/// always positive; the Type says which direction the money moved.
/// </summary>
public enum TransactionType
{
    Deposit,
    Withdrawal,
    TransferIn,
    TransferOut,
    Interest
}

public enum UserRole
{
    Admin,
    Customer
}
