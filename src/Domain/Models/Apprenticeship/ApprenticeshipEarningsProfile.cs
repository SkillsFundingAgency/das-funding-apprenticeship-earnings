using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using UUIDNext;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System.Collections.ObjectModel;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths;
using EnglishAndMathsDomainModel = SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;

public class ApprenticeshipEarningsProfile : BaseEarningsProfile<ApprenticeshipEarningsProfileEntity>
{
    private List<ApprenticeshipInstalment> _instalments;

    public IReadOnlyCollection<ApprenticeshipInstalment> Instalments => new ReadOnlyCollection<ApprenticeshipInstalment>(_instalments);
    public IReadOnlyCollection<AdditionalPayment> AdditionalPayments => Entity.ApprenticeshipAdditionalPayments.Select(AdditionalPayment.Get).ToList().AsReadOnly();
    public IReadOnlyCollection<EnglishAndMathsDomainModel> MathsAndEnglishCourses => Entity.EnglishAndMathsCourses.Select(EnglishAndMathsDomainModel.Get).ToList().AsReadOnly();
    public EnglishAndMathsCourseChanges EnglishAndMathsCourseChanges { get; private set; } = new();

    /// <summary>
    /// FLP-2287 (option 2): when the provider has opted out, earnings for delivery periods from this date onwards are not kept.
    /// Applied on every update so that recalculations do not bring them back.
    /// </summary>
    public DateTime? EarningsCutOffDate { get; set; }

    public ApprenticeshipEarningsProfile(decimal onProgramTotal,
        List<ApprenticeshipInstalment> instalments,
        List<AdditionalPayment> additionalPayments,
        List<EnglishAndMathsDomainModel> mathsAndEnglishCourses,
        decimal completionPayment,
        Guid episodeKey,
        bool isApproved,
        Action<AggregateComponent> addChildToRoot,
        string calculationData): base(onProgramTotal, completionPayment, episodeKey, isApproved, calculationData, addChildToRoot)
    {
        Entity.Instalments = instalments.ToModels<ApprenticeshipInstalment, ApprenticeshipInstalmentEntity>(model=> model.EarningsProfileId = EarningsProfileId);
        Entity.ApprenticeshipAdditionalPayments = additionalPayments.ToModels<AdditionalPayment, ApprenticeshipAdditionalPaymentEntity>(model => model.EarningsProfileId = EarningsProfileId);
        Entity.EnglishAndMathsCourses = mathsAndEnglishCourses.ToModels((EnglishAndMathsEntity model) => model.EarningsProfileId = EarningsProfileId);
        _instalments = instalments;

        AddEvent(Entity.CreatedEarningsProfileUpdatedEvent(true));
        Entity.EnglishAndMathsCourses.ForEach(x => AddEvent(x.CreateEnglishAndMathsEarningsProfileUpdatedEvent(EarningsProfileId)));
    }

    public ApprenticeshipEarningsProfile(ApprenticeshipEarningsProfileEntity model, Action<AggregateComponent> addChildToRoot) : base(model, addChildToRoot)
    {
        _instalments = model.Instalments?.Select(ApprenticeshipInstalment.Get).ToList() ?? new List<ApprenticeshipInstalment>();
    }
    public void Update(
        ISystemClockService systemClock,
        decimal? onProgramTotal = null, 
        List<ApprenticeshipInstalment>? instalments = null, 
        List<AdditionalPayment>? additionalPayments = null, 
        List<EnglishAndMathsDomainModel>? mathsAndEnglishCourses = null,
        decimal? completionPayment = null,
        string? calculationData = null,
        bool forceNewVersion = false
    )
    {
        var versionChanged = forceNewVersion;

        if (EarningsCutOffDate.HasValue)
        {
            var cutOff = EarningsCutOffDate.Value;
            instalments = instalments?.Where(x => EarningsCutOff.IsRetained(x.AcademicYear, x.DeliveryPeriod, cutOff)).ToList();
            additionalPayments = additionalPayments?.Where(x => EarningsCutOff.IsRetained(x.AcademicYear, x.DeliveryPeriod, cutOff)).ToList();
            mathsAndEnglishCourses?.ForEach(x => x.RemoveFromCutOff(cutOff));
        }

        if (onProgramTotal.HasValue && Entity.OnProgramTotal != onProgramTotal.Value)
        {
            Entity.OnProgramTotal = onProgramTotal.Value;
            versionChanged = true;
        }

        if (instalments != null && !instalments.AreSame(Entity.Instalments))
        {
            Entity.Instalments = instalments!.ToModels<ApprenticeshipInstalment, ApprenticeshipInstalmentEntity>();
            _instalments = instalments!;
            versionChanged = true;
        }
            
        if (additionalPayments != null && !additionalPayments.AreSame(Entity.ApprenticeshipAdditionalPayments))
        {
            Entity.ApprenticeshipAdditionalPayments = additionalPayments!.ToModels<AdditionalPayment, ApprenticeshipAdditionalPaymentEntity>();
            versionChanged = true;
        }

        // English and Maths courses are versioned and archived individually, so changes to them do not generate a new earnings profile version
        if (mathsAndEnglishCourses != null)
        {
            UpdateEnglishAndMathsCourses(mathsAndEnglishCourses);
        }

        if (completionPayment.HasValue && Entity.CompletionPayment != completionPayment.Value)
        {
            Entity.CompletionPayment = completionPayment.Value;
            versionChanged = true;
        }

        if (!string.IsNullOrEmpty(calculationData) && Entity.CalculationData != calculationData)
        {
            Entity.CalculationData = calculationData;
            versionChanged = true;
        }

        if (versionChanged)
        {
            Entity.Version = Uuid.NewDatabaseFriendly(Database.SqlServer);
            PurgeEventsOfType<EarningsProfileUpdatedEvent>();// Remove previous update events so only the latest is kept
            var archiveEvent = Entity.CreatedEarningsProfileUpdatedEvent();
            AddEvent(archiveEvent);
        }
    }

    /// <summary>
    /// FLP-2287 (option 2): removes the earnings from the cut-off date onwards, versioning the profile and each English and Maths course
    /// that changes so that history is archived and payments are informed.
    /// </summary>
    public void ApplyEarningsCutOff(ISystemClockService systemClock)
    {
        if (!EarningsCutOffDate.HasValue) return;

        var cutOff = EarningsCutOffDate.Value;

        // Update applies the cut-off to the instalments and additional payments it is given
        Update(systemClock, instalments: _instalments.ToList(), additionalPayments: AdditionalPayments.ToList());

        // English and Maths courses are versioned individually
        EnglishAndMathsCourseChanges = new EnglishAndMathsCourseChanges();
        foreach (var course in (Entity.EnglishAndMathsCourses ?? []).Where(c => !c.IsRemoved))
        {
            var removed = course.Instalments.RemoveAll(i => !EarningsCutOff.IsRetained(i.AcademicYear, i.DeliveryPeriod, cutOff))
                        + course.AdditionalPayments.RemoveAll(p => !EarningsCutOff.IsRetained(p.AcademicYear, p.DeliveryPeriod, cutOff));

            if (removed == 0) continue;

            OnEnglishAndMathsCourseChanged(course);
            EnglishAndMathsCourseChanges.Changed.Add(course.Key);
        }
    }

    /// <summary>True if any instalment or additional payment (including English and Maths) is left in the profile.</summary>
    public bool HasEarnings =>
        Entity.Instalments.Count > 0
        || Entity.ApprenticeshipAdditionalPayments.Count > 0
        || (Entity.EnglishAndMathsCourses ?? []).Any(c => !c.IsRemoved && (c.Instalments.Count > 0 || c.AdditionalPayments.Count > 0));

    /// <summary>
    /// Some payments are not calculated, but are instead added to the earnings profile via an external process.
    /// In the event of a recalculation, these payments should be preserved.
    /// This method returns the list of payments that are not calculated.
    /// </summary>
    public IReadOnlyCollection<AdditionalPayment> PersistentAdditionalPayments()
    {
        return Entity.ApprenticeshipAdditionalPayments
            .Where(x=> x.AdditionalPaymentType == InstalmentTypes.LearningSupport)
            .Select(AdditionalPayment.Get)
            .ToList().AsReadOnly();
    }

    /// <summary>
    /// Maths and English courses are not calculated, but are instead added to the earnings profile via an external process.
    /// In the event of a recalculation, these should be preserved.
    /// This method returns the courses so that they can be preserved.
    /// </summary>
    public IReadOnlyCollection<EnglishAndMathsDomainModel> PersistentMathsAndEnglishCourses()
    {
        if (Entity.EnglishAndMathsCourses == null)
        {
            return new List<EnglishAndMathsDomainModel>();
        }

        return Entity.EnglishAndMathsCourses
            .Select(EnglishAndMathsDomainModel.Get)
            .ToList().AsReadOnly();
    }

    public static ApprenticeshipEarningsProfile Get(ApprenticeshipEpisode episode, ApprenticeshipEarningsProfileEntity model)
    {
        var profile =  new ApprenticeshipEarningsProfile(model, episode.AddChildToRoot);
        return profile;
    }

    private bool UpdateEnglishAndMathsCourses(List<EnglishAndMathsDomainModel> updatedCourses)
    {
        Entity.EnglishAndMathsCourses ??= [];

        EnglishAndMathsCourseChanges = new EnglishAndMathsCourseChanges();
        var updatedLookup = updatedCourses.ToDictionary(c => (c.LearnAimRef, c.StartDate));

        // 1. Remove any courses no longer present. These are hard deleted until the learning is approved, as payments
        // will never have been sent them, and soft deleted after approval so payments can be told their earnings are removed
        foreach (var existing in Entity.EnglishAndMathsCourses.Where(c => !updatedLookup.ContainsKey((c.LearnAimRef, c.StartDate))).ToList())
        {
            if (!IsApproved)
            {
                Entity.EnglishAndMathsCourses.Remove(existing);
                PurgeEventsOfType<EarningsProfileForEnglishAndMathsUpdatedEvent>(x => x.EnglishAndMathsKey == existing.Key);
                EnglishAndMathsCourseChanges.Removed.Add(existing.Key);
                continue;
            }

            if (!RemoveEnglishAndMathsCourse(existing))
            {
                continue;
            }

            OnEnglishAndMathsCourseChanged(existing);
            EnglishAndMathsCourseChanges.Removed.Add(existing.Key);
        }

        // 2. Update matched courses (reinstating any that were removed) and add new ones
        foreach (var updated in updatedCourses)
        {
            var existing = Entity.EnglishAndMathsCourses.FirstOrDefault(c => c.LearnAimRef == updated.LearnAimRef && c.StartDate == updated.StartDate);

            if (existing is null)
            {
                var newCourse = updated.GetEntity();
                newCourse.EarningsProfileId = EarningsProfileId;
                Entity.EnglishAndMathsCourses.Add(newCourse);
                OnEnglishAndMathsCourseChanged(newCourse, generateNewVersion: false);
                EnglishAndMathsCourseChanges.Created.Add(newCourse.Key);
                continue;
            }

            if (updated.AreSame(existing))
            {
                continue;
            }

            var isReinstated = existing.IsRemoved && !updated.IsRemoved;

            UpdateEnglishAndMathsCourse(existing, updated);
            OnEnglishAndMathsCourseChanged(existing);

            if (isReinstated)
            {
                EnglishAndMathsCourseChanges.Reinstated.Add(existing.Key);
            }
            else
            {
                EnglishAndMathsCourseChanges.Changed.Add(existing.Key);
            }
        }

        return EnglishAndMathsCourseChanges.HasChanges;
    }

    private void OnEnglishAndMathsCourseChanged(EnglishAndMathsEntity course, bool generateNewVersion = true)
    {
        if (generateNewVersion)
        {
            course.Version = Uuid.NewDatabaseFriendly(Database.SqlServer);
        }

        PurgeEventsOfType<EarningsProfileForEnglishAndMathsUpdatedEvent>(x => x.EnglishAndMathsKey == course.Key);// Remove previous update events for this course so only the latest is kept
        AddEvent(course.CreateEnglishAndMathsEarningsProfileUpdatedEvent(EarningsProfileId));
    }

    private static bool RemoveEnglishAndMathsCourse(EnglishAndMathsEntity course)
    {
        if (course is { IsRemoved: true, Instalments.Count: 0, AdditionalPayments.Count: 0 })
        {
            return false;
        }

        course.IsRemoved = true;
        course.Instalments.Clear();
        course.AdditionalPayments.Clear();
        return true;
    }

    private static void UpdateEnglishAndMathsCourse(EnglishAndMathsEntity existing, EnglishAndMathsDomainModel updated)
    {
        existing.StartDate = updated.StartDate;
        existing.EndDate = updated.EndDate;
        existing.Amount = updated.Amount;
        existing.WithdrawalDate = updated.WithdrawalDate;
        existing.CompletionDate = updated.CompletionDate;
        existing.PauseDate = updated.PauseDate;
        existing.CombinedFundingAdjustmentPercentage = updated.CombinedFundingAdjustmentPercentage;
        existing.IsRemoved = updated.IsRemoved;

        // Sync Instalments
        existing.Instalments.SyncByKey(
            updated.Instalments,
            existingKey: i => (i.AcademicYear, i.DeliveryPeriod, i.Type),
            updatedKey: i => (i.AcademicYear, i.DeliveryPeriod, i.Type.ToString()),
            updateExisting: (ex, up) =>
            {
                ex.Amount = up.Amount;
            },
            createNew: up => up.GetEntity()
        );

        // Sync Periods in Learning
        existing.PeriodsInLearning.SyncByKey(
            updated.PeriodsInLearning,
            existingKey: p => p.StartDate.Date,
            updatedKey: p => p.StartDate.Date,
            updateExisting: (ex, up) =>
            {
                ex.EndDate = up.EndDate;
                ex.OriginalExpectedEndDate = up.OriginalExpectedEndDate;
            },
            createNew: up => up.GetEntity()
        );

        // Sync Additional Payments (e.g. Learning Support)
        existing.AdditionalPayments.SyncByKey(
            updated.AdditionalPayments,
            existingKey: p => (p.AcademicYear, p.DeliveryPeriod, p.DueDate, p.AdditionalPaymentType),
            updatedKey: p => (p.AcademicYear, p.DeliveryPeriod, p.DueDate, p.AdditionalPaymentType),
            updateExisting: (ex, up) =>
            {
                ex.Amount = up.Amount;
            },
            createNew: up => up.GetEntity()
        );
    }
}