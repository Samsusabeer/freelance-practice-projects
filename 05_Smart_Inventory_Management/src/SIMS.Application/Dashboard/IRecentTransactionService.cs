namespace SIMS.Application.Dashboard;

public interface IRecentTransactionService
{
    IReadOnlyList<RecentTransaction>
        GetRecentTransactions(int limit = 5);
}
