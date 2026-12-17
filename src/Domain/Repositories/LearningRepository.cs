using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.ShortCourse;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;

public class LearningRepository : ILearningRepository
{
    private readonly Lazy<ApprenticeshipEarningsDataContext> _lazyContext;
    private readonly ILearningFactory _learningFactory;
    private readonly IMessageSession _messageSession;

    private ApprenticeshipEarningsDataContext DbContext => _lazyContext.Value;

    public LearningRepository(Lazy<ApprenticeshipEarningsDataContext> dbContext, ILearningFactory learningFactory, IMessageSession messageSession)
    {
        _lazyContext = dbContext;
        _learningFactory = learningFactory;
        _messageSession = messageSession;
    }

    public async Task Add<TEntity, TEpisode>(BaseLearning<TEntity, TEpisode> learning) where TEntity : BaseLearningEntity where TEpisode : BaseEpisode
    {
        var entity = learning.GetModel();
        await DbContext.AddAsync(entity);
        await DbContext.SaveChangesAsync();
        await ReleaseEvents(learning);
    }

    public async Task<ApprenticeshipLearning?> GetApprenticeshipLearning(Guid key)
    {
        var learning = await DbContext.ApprenticeshipLearnings
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.Instalments)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.ApprenticeshipAdditionalPayments)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.Prices)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
                .ThenInclude(y => y.PeriodsInLearning)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
                .ThenInclude(y => y.Instalments)
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.EnglishAndMathsCourses)
                .ThenInclude(y => y.AdditionalPayments)
            .Include(x=> x.Episodes)
                .ThenInclude(y=> y.PeriodsInLearning)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.LearningKey == key);

        if (learning == null) return null;

        var apprenticeshipLearning = _learningFactory.GetExistingApprenticeship(learning);

        // FLP-2287 (option 2): earnings for opted out providers are cut off, so that later recalculations do not bring them back
        var ukprns = apprenticeshipLearning.Episodes.Select(x => x.UKPRN).Distinct().ToList();
        var cutOffDates = await DbContext.ProviderOptOuts
            .Where(x => ukprns.Contains(x.Ukprn))
            .ToDictionaryAsync(x => x.Ukprn, x => x.EarningsCutOffDate);

        if (cutOffDates.Count > 0)
        {
            apprenticeshipLearning.SetEarningsCutOffs(cutOffDates);
        }

        return apprenticeshipLearning;
    }

    public async Task<ShortCourseLearning?> GetShortCourseLearning(Guid key)
    {
        var learning = await DbContext.ShortCourseLearnings
            .Include(x => x.Episodes)
                .ThenInclude(y => y.EarningsProfile)
                .ThenInclude(y => y.Instalments)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.LearningKey == key);

        return learning == null ? null : _learningFactory.GetExistingShortCourse(learning);
    }

    public async Task Update(ApprenticeshipLearning learning)
    {
        await DbContext.SaveChangesAsync();
        await ReleaseEvents(learning);
    }

    public async Task Update(ShortCourseLearning learning)
    {
        await DbContext.SaveChangesAsync();
        await ReleaseEvents(learning);
    }

    /// <summary>
    /// TODO (FLP-2287): do we want to soft delete here for auditing purposes instead of hard deleting? This removes the
    /// earnings history as well as the current earnings, so there will be no record in Earnings of what was calculated or sent to Payments.
    /// </summary>
    public async Task HardDeleteApprenticeshipLearning(Guid key)
    {
        // The tables have no cascading deletes and the history tables reference the earnings profile, so rows are deleted child-first
        var episodeKeys = DbContext.ApprenticeshipEpisodes.Where(e => e.LearningKey == key).Select(e => e.Key);
        var profileIds = DbContext.EarningsProfiles.Where(p => episodeKeys.Contains(p.EpisodeKey)).Select(p => p.EarningsProfileId);
        var englishAndMathsKeys = DbContext.Set<EnglishAndMathsEntity>().Where(e => profileIds.Contains(e.EarningsProfileId)).Select(e => e.Key);

        await using var transaction = await DbContext.Database.BeginTransactionAsync();

        await DbContext.Set<EnglishAndMathsInstalmentEntity>().Where(x => englishAndMathsKeys.Contains(x.EnglishAndMathsKey)).ExecuteDeleteAsync();
        await DbContext.MathsAndEnglishPeriodsInLearning.Where(x => englishAndMathsKeys.Contains(x.EnglishAndMathsKey)).ExecuteDeleteAsync();
        await DbContext.EnglishAndMathsAdditionalPayments.Where(x => englishAndMathsKeys.Contains(x.EnglishAndMathsKey)).ExecuteDeleteAsync();
        await DbContext.EnglishAndMathsEarningsProfileHistories.Where(x => profileIds.Contains(x.EarningsProfileId)).ExecuteDeleteAsync();
        await DbContext.Set<EnglishAndMathsEntity>().Where(x => profileIds.Contains(x.EarningsProfileId)).ExecuteDeleteAsync();

        // Nb. AdditionalPaymentHistoryEntity is not deleted: it maps to Domain.AdditionalPaymentHistory, which is not in the Database project (stale entity)
        await DbContext.AdditionalPayments.Where(x => profileIds.Contains(x.EarningsProfileId)).ExecuteDeleteAsync();
        await DbContext.Instalments.Where(x => profileIds.Contains(x.EarningsProfileId)).ExecuteDeleteAsync();
        await DbContext.EarningsProfileHistories2.Where(x => profileIds.Contains(x.EarningsProfileId)).ExecuteDeleteAsync();
        await DbContext.EarningsProfiles.Where(x => episodeKeys.Contains(x.EpisodeKey)).ExecuteDeleteAsync();

        await DbContext.EpisodePeriodsInLearnings.Where(x => episodeKeys.Contains(x.EpisodeKey)).ExecuteDeleteAsync();
        await DbContext.EpisodePrices.Where(x => episodeKeys.Contains(x.EpisodeKey)).ExecuteDeleteAsync();
        await DbContext.ApprenticeshipEpisodes.Where(x => x.LearningKey == key).ExecuteDeleteAsync();
        await DbContext.ApprenticeshipLearnings.Where(x => x.LearningKey == key).ExecuteDeleteAsync();

        await transaction.CommitAsync();

        // anything already loaded for this learning is now stale
        DbContext.ChangeTracker.Clear();
    }

    private async Task ReleaseEvents(AggregateRoot learning)
    {
        foreach (var @event in learning.FlushEvents())
        {
            await _messageSession.Publish(@event);
        }
    }
}
