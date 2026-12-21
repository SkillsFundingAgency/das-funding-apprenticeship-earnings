using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.ApprenticeshipFunding;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;
using System.Collections.ObjectModel;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;

public class ApprenticeshipEpisode : BaseEpisode<ApprenticeshipEpisodeEntity, ApprenticeshipEarningsProfile>
{
    private List<ApprenticeshipPrice> _prices;
    private List<ApprenticeshipPeriodInLearning> _periodsInLearning;

    public string TrainingCode => _entity.TrainingCode;
    public DateTime? PauseDate => _entity.PauseDate;
    public decimal FundingBandMaximum => _entity.FundingBandMaximum;
    public bool IsRemoved => _entity.IsRemoved;
    public bool IsApproved => _earningsProfile?.IsApproved ?? false;
    public long EmployerAccountId => _entity.EmployerAccountId;
    public string LegalEntityName => _entity.LegalEntityName;
    public long? FundingEmployerAccountId => _entity.FundingEmployerAccountId;
    public Types.FundingPlatform FundingPlatform => _entity.FundingPlatform;
    public bool FurtherApprovalNeeded => _entity.FurtherApprovalNeeded;
    public bool UsingEarnAndPayCalc => _entity.UsingEarnAndPayCalc;

    public IReadOnlyCollection<ApprenticeshipPrice> Prices => new ReadOnlyCollection<ApprenticeshipPrice>(_prices);
    public IReadOnlyCollection<ApprenticeshipPeriodInLearning> EpisodePeriodsInLearning => new ReadOnlyCollection<ApprenticeshipPeriodInLearning>(_periodsInLearning);
    public List<(ApprenticeshipPeriodInLearning, List<PriceInPeriod>)> PeriodsInLearningWithMatchedPrices => EpisodePeriodsInLearning.Select(x => GetPricesForPeriod(x, Prices.ToList())).ToList(); //todo don't need this but some of the linked code (extensions) will be useful
    public DateTime? LastDayOfLearning => this.GetLastDayOfLearning();

    public bool HasEarningsProfileVersionUpdate { get; set; }

    public string FundingLineType => AgeAtStartOfApprenticeship < 19
            ? "16-18 Apprenticeship (Employer on App Service)"
            : "19+ Apprenticeship (Employer on App Service)";

    private ApprenticeshipEpisode(ApprenticeshipEpisodeEntity entity, DateTime dateOfBirth, Action<AggregateComponent> addChildToRoot) : base(entity, addChildToRoot)
    {

        _prices = _entity.Prices.Select(ApprenticeshipPrice.Get).ToList();
        _periodsInLearning = _entity.PeriodsInLearning.Select(ApprenticeshipPeriodInLearning.Get).ToList();
        if (_entity.EarningsProfile != null)
        {
            _earningsProfile = this.GetEarningsProfileFromModel(_entity.EarningsProfile);
        }

        UpdateAgeAtStart(dateOfBirth);
    }

    internal static ApprenticeshipEpisode Get(ApprenticeshipLearning learning, ApprenticeshipEpisodeEntity entity)
    {
        var episode = new ApprenticeshipEpisode(entity, learning.DateOfBirth, learning.AddChildToRoot);
        return episode;
    }

    public void Remove(ApprenticeshipLearning learning, ISystemClockService systemClock)
    {
        _entity.IsRemoved = true;
        RemoveEarnings(systemClock);
        AddEvent(this.CreateApprenticeshipEarningsRecalculatedEvent(learning.LearningKey));
    }

    private void RemoveEarnings(ISystemClockService systemClock)
    {
        if (_earningsProfile == null) return;
        _earningsProfile.Update(
            systemClock,
            instalments: [],
            additionalPayments: [],
            mathsAndEnglishCourses: [],
            onProgramTotal: 0m,
            completionPayment: 0m,
            calculationData: "{}");
        UpdatePeriodsInLearning([]);
    }

    /// <summary>
    /// Update (store only): creates an earnings profile with no earnings for an episode that is not using the Earn and Pay calculation (opted out),
    /// so that English and Maths and Learning Support can still be stored against it. Marks the episode as not using the calculation.
    /// Use <see cref="CalculateOnProgramme"/> to generate earnings.
    /// </summary>
    public void CreateBlankEarningsProfile(bool isApproved)
    {
        if (_earningsProfile != null)
        {
            throw new InvalidOperationException($"Episode {EpisodeKey} already has an earnings profile.");
        }

        _entity.UsingEarnAndPayCalc = false;

        _earningsProfile = this.CreateEarningsProfile(0m, [], [], [], 0m, EpisodeKey, isApproved, "{}");
        _entity.EarningsProfile = _earningsProfile.GetModel();
    }

    /// <summary>
    /// Update (store only) for an episode that is not using the Earn and Pay calculation (opted out).
    /// With no earnings profile yet, a blank one is created. With an existing unapproved profile, any calculated earnings are cleared
    /// (raising <see cref="ApprenticeshipEarningsRecalculatedEvent"/> only if there were earnings to clear) and the episode is marked as
    /// not using the calculation. An episode already stored without earnings is left as it is.
    /// </summary>
    public void UpdateWithoutCalculating(ApprenticeshipLearning learning, ISystemClockService systemClock)
    {
        if (_earningsProfile == null)
        {
            CreateBlankEarningsProfile(isApproved: false);
            return;
        }

        if (_earningsProfile.IsApproved)
        {
            throw new InvalidOperationException($"Episode {EpisodeKey} is approved, its earnings cannot be cleared.");
        }

        _entity.UsingEarnAndPayCalc = false;

        var hadEarnings = _earningsProfile.Instalments.Any()
                          || _earningsProfile.AdditionalPayments.Any()
                          || _earningsProfile.MathsAndEnglishCourses.Any(c => c.Instalments.Any())
                          || _earningsProfile.OnProgramTotal != 0m
                          || _earningsProfile.CompletionPayment != 0m;

        if (!hadEarnings) return;

        _entity.IsRemoved = false;
        _earningsProfile.Update(
            systemClock,
            instalments: [],
            additionalPayments: [],
            mathsAndEnglishCourses: [],
            onProgramTotal: 0m,
            completionPayment: 0m,
            calculationData: "{}");

        AddEvent(this.CreateApprenticeshipEarningsRecalculatedEvent(learning.LearningKey));
    }

    public void UseEarnAndPayCalc()
    {
        _entity.UsingEarnAndPayCalc = true;
    }

    public void SetFundingPlatform(FundingPlatform fundingPlatform)
    {
        _entity.FundingPlatform = fundingPlatform;
    }

    public void Reinstate()
    {
        _entity.IsRemoved = false;
    }

    public void CalculateOnProgramme(ApprenticeshipLearning learning, ISystemClockService systemClock, string calculationData, bool initialGenerationIsApproved = true)
    {
        Reinstate();

        var (instalments, additionalPayments, onProgramTotal, completionPayment) = GenerateBasicEarnings(learning);
   
        // Qualifying period logic must happen before completion and balancing
        if (LastDayOfLearning.HasValue)
        {
            instalments = OnProgramPayments.RemoveAfterLastDayOfLearning(instalments, EpisodePeriodsInLearning, LastDayOfLearning.Value);
            additionalPayments = AdditionalPayments.RemoveAfterLastDayOfLearning(additionalPayments, LastDayOfLearning.Value);
        }

        // Completion date drives balancing instalments, achievement date drives completion instalments. This may be updated in FLP-1515 to reduce this confusion.
        if (_entity.CompletionDate != null)
        {
            instalments = BalancingInstalments.BalanceInstalmentsForCompletion(_entity.CompletionDate.Value, instalments, _entity.Prices.MaxBy(x => x.EndDate), EpisodePeriodsInLearning, onProgramTotal);
        }

        if (_entity.AchievementDate != null && completionPayment > 0)
        {
            var completionInstalment = CompletionInstalments.GenerationCompletionInstalment(_entity.AchievementDate.Value, completionPayment, _entity.Prices.MaxBy(x => x.EndDate)!.Key);
            instalments = instalments.Append(completionInstalment).ToList();
        }

        if (_earningsProfile == null)
        {
            _earningsProfile = this.CreateEarningsProfile(onProgramTotal, instalments, additionalPayments, new List<EnglishAndMaths.EnglishAndMaths>(), completionPayment, EpisodeKey, initialGenerationIsApproved, calculationData);
            _entity.EarningsProfile = _earningsProfile.GetModel();
        }
        else
        {
            if (!initialGenerationIsApproved && _earningsProfile.IsApproved)
            {
                _earningsProfile.SetApprovalStatus(false);
            }

            additionalPayments.AddRange(AdditionalPayments.RemoveLearningSupportNotQualifying(EarningsProfile!.PersistentAdditionalPayments().ToList(), EpisodePeriodsInLearning, LastDayOfLearning));
            _earningsProfile.Update(systemClock,
                instalments: instalments,
                additionalPayments: additionalPayments,
                onProgramTotal: onProgramTotal,
                completionPayment: completionPayment);
        }

        if (_earningsProfile.HasEvent<EarningsProfileUpdatedEvent>(x => !x.InitialGeneration)) // if earnings were updated, raise recalculated event except on initial generation, which is handled by the EarningsGenerationEvent publishing logic elsewhere (this is done here instead of in earningProfile as here we have access to the apprenticeship)
        {
            AddEvent(this.CreateApprenticeshipEarningsRecalculatedEvent(learning.LearningKey));
            HasEarningsProfileVersionUpdate = true;
        }
    }

    public void CalculateOnProgram(ApprenticeshipLearning learning, ISystemClockService systemClock, string calculationData)
    {
        CalculateOnProgramme(learning, systemClock, calculationData);
    }

    public void UpdateStaticLearningDetails(long ukprn, long employerAccountId, long? fundingEmployerAccountId, EmployerType employerType, string trainingCode, string legalEntityName)
    {
        _entity.Ukprn = ukprn;
        _entity.EmployerAccountId = employerAccountId;
        _entity.FundingEmployerAccountId = fundingEmployerAccountId;
        _entity.EmployerType = employerType;
        _entity.TrainingCode = trainingCode;
        _entity.LegalEntityName = legalEntityName;
    }

    /// <summary>
    /// Adds additional earnings to an apprenticeship that are not included in the standard earnings calculation process.
    /// Some earnings are generated separately using this endpoint, while others are handled as part of the normal process.
    /// </summary>
    public void AddAdditionalEarnings(List<AdditionalPayment> additionalPayments, string additionalPaymentType, ISystemClockService systemClock)
    {
        // verify that all additional payments are of the same type
        if (additionalPayments.Select(x => x.AdditionalPaymentType).Distinct().Count() > 1)
        {
            throw new InvalidOperationException("All additional payments must be of the same type.");
        }

        // Retain only additional payments of a different type
        var existingAdditionalPayments = EarningsProfile!.AdditionalPayments.Where(x => x.AdditionalPaymentType != additionalPaymentType).ToList();

        existingAdditionalPayments.AddRange(additionalPayments);

        // Learning support is not earned for learners withdrawn before the end of the qualifying period
        AdditionalPayments.RemoveLearningSupportNotQualifying(existingAdditionalPayments, EpisodePeriodsInLearning, LastDayOfLearning);

        _earningsProfile!.Update(
            systemClock,
            additionalPayments: existingAdditionalPayments);

        if (_earningsProfile.HasEvent<EarningsProfileUpdatedEvent>(x => !x.InitialGeneration))
        {
            HasEarningsProfileVersionUpdate = true;
        }
    }

    /// <summary>
    /// Generates the employer hiring grant earnings
    /// </summary>
    public void GenerateHiringGrant(DateTime eligibleFromDate, ISystemClockService systemClock)
    {
        if (_earningsProfile == null) return;

        var hiringGrantPayments = IsRemoved
            ? []
            : HiringGrantPayments.GenerateHiringGrantPayments(EmployerType, AgeAtStartOfApprenticeship, _prices.Min(p => p.StartDate), eligibleFromDate, LastDayOfLearning, _periodsInLearning);

        var hiringGrants = hiringGrantPayments
            .Select(x => new AdditionalPayment(x.AcademicYear, x.DeliveryPeriod, x.Amount, x.DueDate, x.IncentiveType))
            .ToList();

        AddAdditionalEarnings(hiringGrants, InstalmentTypes.EmployerHiringGrant, systemClock);
    }

    /// <summary>
    /// Generates a new earnings profile version where one has not already been generated, so that payments are informed
    /// of changes which do not affect the earnings themselves (e.g. a withdrawal which leaves the instalments unchanged).
    /// </summary>
    public void GenerateNewEarningsProfileVersion(ISystemClockService systemClock)
    {
        if (_earningsProfile == null || HasEarningsProfileVersionUpdate) return;

        _earningsProfile.Update(systemClock, forceNewVersion: true);
        HasEarningsProfileVersionUpdate = true;
    }

    public void RemoveAdditionalEarnings(ISystemClockService systemClock)
    {
        _earningsProfile!.Update(systemClock, additionalPayments: new List<AdditionalPayment>());
    }

    /// <summary>
    /// Updates earnings for Maths and English courses to an apprenticeship.
    /// Existing courses not present in the supplied list are marked as removed once the learning is approved, and deleted before then.
    /// Each course is versioned individually, so this does not generate a new earnings profile version.
    /// </summary>
    public void UpdateEnglishAndMaths(List<EnglishAndMaths.EnglishAndMaths> mathsAndEnglishCourses, ISystemClockService systemClock)
    {
        _earningsProfile!.Update(systemClock, mathsAndEnglishCourses: mathsAndEnglishCourses);
    }

    public void UpdatePrices(List<LearningEpisodePrice> updatedPrices)
    {
        if (this.PricesAreIdentical(updatedPrices))
            return;

        foreach (var existingPrice in _prices.ToList())
        {
            var updatedPrice = updatedPrices.SingleOrDefault(x => x.Key == existingPrice.PriceKey);
            if (updatedPrice != null)
            {
                existingPrice.Update(updatedPrice.StartDate, updatedPrice.EndDate, updatedPrice.TotalPrice);
            }
            else
            {
                _prices.Remove(existingPrice);
                _entity.Prices.Remove(existingPrice.GetEntity());
            }
        }

        var newPrices = updatedPrices
            .Where(x => _prices.All(y => y.PriceKey != x.Key))
            .Select(x => new ApprenticeshipPrice(x.Key, x.StartDate, x.EndDate, x.TotalPrice))
            .ToList();
        _entity.Prices.AddRange(newPrices.Select(x => x.GetEntity()));
        _prices.AddRange(newPrices);
    }

    /// <summary>
    /// Records whether a change to this episode is waiting for further approval
    /// </summary>
    public void UpdateFurtherApprovalNeeded(ApprenticeshipLearning learning, bool furtherApprovalNeeded)
    {
        var isFlagSet = furtherApprovalNeeded && !_entity.FurtherApprovalNeeded;
        _entity.FurtherApprovalNeeded = furtherApprovalNeeded;

        if (isFlagSet && FundingPlatform is Types.FundingPlatform.DAS)
        {
            AddEvent(new WithholdPaymentsForLearningEvent
            {
                UKPRN = UKPRN,
                ULN = long.Parse(learning.Uln),
                LearningKey = learning.LearningKey,
                CourseCode = TrainingCode.Trim(),
                LearningType = Payments.EarningEvents.Messages.External.LearningType.Apprenticeship,
                CourseType = Payments.EarningEvents.Messages.External.CourseType.Apprenticeship
            });
        }
    }

    /// <summary>
    /// Clears a pending further approval once it is approved, releasing the withheld earnings
    /// </summary>
    public void ApplyFurtherApproval(Guid learnerKey, string learnerRef)
    {
        if (!_entity.FurtherApprovalNeeded) return;

        _entity.FurtherApprovalNeeded = false;

        AddEvent(new ApprenticeshipPayableEarningsUpdatedEvent
        {
            LearningKey = _entity.LearningKey,
            EpisodeKey = EpisodeKey,
            LearnerKey = learnerKey,
            LearnerRef = learnerRef
        });
    }

    public void UpdatePause(DateTime? pauseDate)
    {
        _entity.PauseDate = pauseDate;
    }

    public void UpdatePeriodsInLearning(List<ApprenticeshipPeriodInLearning> newPeriodsInLearning)
    {
        // Remove periods in learning that are no longer present
        foreach (var existingPeriodInLearning in _periodsInLearning.ToList())
        {
            bool stillExists = newPeriodsInLearning.Any(nb =>
                nb.StartDate == existingPeriodInLearning.StartDate &&
                nb.EndDate == existingPeriodInLearning.EndDate &&
                nb.OriginalExpectedEndDate == existingPeriodInLearning.OriginalExpectedEndDate);

            if (!stillExists)
            {
                _periodsInLearning.Remove(existingPeriodInLearning);
                _entity.PeriodsInLearning.Remove(existingPeriodInLearning.GetEntity());
            }
        }

        // Add new periods in learning that do not already exist
        foreach (var newPeriodInLearning in newPeriodsInLearning)
        {
            bool alreadyExists = _periodsInLearning.Any(eb =>
                eb.StartDate == newPeriodInLearning.StartDate &&
                eb.EndDate == newPeriodInLearning.EndDate);

            if (!alreadyExists)
            {
                _periodsInLearning.Add(newPeriodInLearning);
                _entity.PeriodsInLearning.Add(newPeriodInLearning.GetEntity());
            }
        }
    }

    private (ApprenticeshipPeriodInLearning, List<PriceInPeriod>) GetPricesForPeriod(ApprenticeshipPeriodInLearning periodInLearning, List<ApprenticeshipPrice> allPrices)
    {
        // Select prices that overlap with this period
        var pricesInPeriod = allPrices
            .Where(p => p.StartDate <= periodInLearning.EffectiveEndDate && p.EndDate >= periodInLearning.StartDate);

        // Clip prices to the boundaries of the period
        var pricePeriods = pricesInPeriod
            .Select(price =>
            {
                var startDate = price.StartDate < periodInLearning.StartDate
                    ? periodInLearning.StartDate
                    : price.StartDate;

                var endDate = price.EndDate > periodInLearning.EffectiveEndDate
                    ? periodInLearning.EffectiveEndDate
                    : price.EndDate;

                return new PriceInPeriod(price, startDate, endDate, periodInLearning.OriginalExpectedEndDate);
            })
            .ToList();

        return (periodInLearning, pricePeriods);
    }

    // This will generate instalments and additional payments not taking into account
    // any external factors (e.g. a break in between periods of learning, these will be applied later)
    private (List<ApprenticeshipInstalment> instalments, List<AdditionalPayment> additionalPayments, decimal onProgramTotal, decimal completionPayment) GenerateBasicEarnings(ApprenticeshipLearning apprenticeship)
    {
        var onProgramPayments = OnProgramPayments.GenerateEarningsForEpisodePrices(PeriodsInLearningWithMatchedPrices, FundingBandMaximum, out var onProgramTotal, out var completionPayment);

        var instalments = onProgramPayments.Select(x => new ApprenticeshipInstalment(x.AcademicYear, x.DeliveryPeriod, x.Amount, x.PriceKey)).ToList();

        var effectiveEndDate = LastDayOfLearning ?? _prices.Max(p => p.EndDate);

        var incentivePayments = IncentivePayments.GenerateIncentivePayments(
            AgeAtStartOfApprenticeship,
            _prices.Min(p => p.StartDate),
            effectiveEndDate,
            apprenticeship.HasEHCP,
            apprenticeship.IsCareLeaver,
            apprenticeship.CareLeaverEmployerConsentGiven,
            _periodsInLearning);

        var additionalPayments = incentivePayments.Select(x => new AdditionalPayment(x.AcademicYear, x.DeliveryPeriod, x.Amount, x.DueDate, x.IncentiveType)).ToList();

        return (instalments, additionalPayments, onProgramTotal, completionPayment);
    }

    public void UpdateAgeAtStart(DateTime dateOfBirth)
    {
        var startDate = _prices.Min(x => x.StartDate);
        _ageAtStartOfApprenticeship = dateOfBirth.CalculateAgeAtDate(Prices.Min(x => x.StartDate));
    }

    public void UpdateFundingBandMaximum(int fundingBandMaximum)
    {
        _entity.FundingBandMaximum = fundingBandMaximum;
    }

    public void ApproveWithoutReleasing(long employerAccountId, long fundingAccountId)
    {
        _earningsProfile!.Approve();
        _entity.EmployerAccountId = employerAccountId;
        _entity.FundingEmployerAccountId = fundingAccountId;
    }

    public override void Approve(long employerAccountId, long fundingAccountId, Guid learnerKey, string learnerRef)
    {
        ApproveWithoutReleasing(employerAccountId, fundingAccountId);

        if (string.IsNullOrWhiteSpace(learnerRef)) return;

        // For learners not on our calc and with no hiring grant, there is nothing to send, so short-circuit to avoid sending an empty payments event
        if (FundingPlatform is not FundingPlatform.DAS && !HasHiringGrant) return;

        AddEvent(new ApprenticeshipPayableEarningsUpdatedEvent
        {
            LearningKey = _entity.LearningKey,
            LearnerKey = learnerKey,
            LearnerRef = learnerRef
        });
    }

    private bool HasHiringGrant =>
        _earningsProfile!.AdditionalPayments.Any(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant);

    public void SetEmployerType(EmployerType employerType)
    {
        _entity.EmployerType = employerType;
    }
}