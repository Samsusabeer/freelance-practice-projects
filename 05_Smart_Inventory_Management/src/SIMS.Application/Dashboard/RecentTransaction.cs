namespace SIMS.Application.Dashboard;

public sealed record RecentTransaction(
    long TransactionId,
    string ReferenceNo,
    string TransactionType,
    DateOnly TransactionDate,
    long Quantity);
