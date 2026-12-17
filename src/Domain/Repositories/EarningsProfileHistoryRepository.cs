using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.ShortCourse;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;

public interface IEarningsProfileHistoryRepository
{
    Task Add(ApprenticeshipEarningsProfileHistoryEntity item);
    Task Add(ShortCourseEarningsProfileHistoryEntity item);
    Task Add(EnglishAndMathsEarningsProfileHistoryEntity item);
}
public class EarningsProfileHistoryRepository(Lazy<ApprenticeshipEarningsDataContext> lazyContext) : IEarningsProfileHistoryRepository
{
    private ApprenticeshipEarningsDataContext DbContext => lazyContext.Value;

    public async Task Add(ApprenticeshipEarningsProfileHistoryEntity item)
    {
        await DbContext.EarningsProfileHistories2.AddAsync(item);

        try
        {
            await DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: ForeignKeyViolation })
        {
            // FLP-2287: the history is written asynchronously from EarningsProfileUpdatedEvent. If the learning has been hard deleted
            // for an opted out provider in the meantime, the profile no longer exists so there is nothing to archive against.
            DbContext.Entry(item).State = EntityState.Detached;
        }
    }

    private const int ForeignKeyViolation = 547;

    public async Task Add(ShortCourseEarningsProfileHistoryEntity item)
    {
        await DbContext.ShortCourseEarningsProfileHistories.AddAsync(item);
        await DbContext.SaveChangesAsync();
    }

    public async Task Add(EnglishAndMathsEarningsProfileHistoryEntity item)
    {
        await DbContext.EnglishAndMathsEarningsProfileHistories.AddAsync(item);
        await DbContext.SaveChangesAsync();
    }
}