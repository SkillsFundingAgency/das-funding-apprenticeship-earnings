using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Interfaces;
using System.Collections.ObjectModel;
using UUIDNext;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths;

public class EnglishAndMaths : IDomainEntity<EnglishAndMathsEntity>
{
    private EnglishAndMathsEntity _entity;
    private List<EnglishAndMathsInstalment> _instalments;
    private List<EnglishAndMathsAdditionalPayment> _additionalPayments;

    public Guid Key => _entity.Key;
    public DateTime StartDate => _entity.StartDate;
    public DateTime EndDate => _entity.EndDate;
    public string Course => _entity.Course;
    public string LearnAimRef => _entity.LearnAimRef;
    public decimal Amount => _entity.Amount;
    public DateTime? WithdrawalDate => _entity.WithdrawalDate;
    public DateTime? CompletionDate => _entity.CompletionDate;
    public DateTime? ActualEndDate => WithdrawalDate ?? CompletionDate ?? PauseDate;
    public DateTime? PauseDate => _entity.PauseDate;
    public decimal? CombinedFundingAdjustmentPercentage => _entity.CombinedFundingAdjustmentPercentage;
    public bool IsRemoved => _entity.IsRemoved;
    public Guid Version => _entity.Version;
    public IReadOnlyCollection<EnglishAndMathsInstalment> Instalments => new ReadOnlyCollection<EnglishAndMathsInstalment>(_instalments);
    public IReadOnlyCollection<EnglishAndMathsPeriodInLearning> PeriodsInLearning => new ReadOnlyCollection<EnglishAndMathsPeriodInLearning>(_entity.PeriodsInLearning.Select(EnglishAndMathsPeriodInLearning.Get).ToList());
    public IReadOnlyCollection<EnglishAndMathsAdditionalPayment> AdditionalPayments => new ReadOnlyCollection<EnglishAndMathsAdditionalPayment>(_additionalPayments);

    private EnglishAndMaths(EnglishAndMathsEntity entity)
    {
        _entity = entity;
        _instalments = entity.Instalments.Select(EnglishAndMathsInstalment.Get).ToList();
        _additionalPayments = entity.AdditionalPayments.Select(EnglishAndMathsAdditionalPayment.Get).ToList();
    }

    public EnglishAndMaths(
        DateTime startDate,
        DateTime endDate,
        string course,
        string learnAimRef,
        decimal amount,
        DateTime? withdrawalDate,
        DateTime? completionDate,
        DateTime? pauseDate,
        decimal? combinedFundingAdjustmentPercentage,
        IEnumerable<IPeriodInLearning> periodsInLearning,
        IEnumerable<EnglishAndMathsAdditionalPayment>? additionalPayments = null)
    {
        _entity = new EnglishAndMathsEntity();
        _entity.Key = Guid.NewGuid();
        _entity.Version = Uuid.NewDatabaseFriendly(Database.SqlServer);
        _entity.StartDate = startDate;
        _entity.EndDate = endDate;
        _entity.Course = course;
        _entity.LearnAimRef = learnAimRef;
        _entity.Amount = amount;
        _entity.CompletionDate = completionDate;
        _entity.WithdrawalDate = withdrawalDate;
        _entity.PauseDate = pauseDate;
        _entity.CombinedFundingAdjustmentPercentage = combinedFundingAdjustmentPercentage;
        _entity.PeriodsInLearning = periodsInLearning.Select(pil => new EnglishAndMathsPeriodInLearningEntity
        {
            Key = Guid.NewGuid(),
            EnglishAndMathsKey = _entity.Key,
            StartDate = pil.StartDate,
            EndDate = pil.EndDate,
            OriginalExpectedEndDate = pil.OriginalExpectedEndDate
        }).ToList();
        _entity.Instalments = EnglishAndMathsPayments.GenerateInstalments(this);

        var withdrawnBeforeQualifying = withdrawalDate.HasValue && !EnglishAndMathsPayments.LearnerQualifiesForEarnings(startDate, endDate, withdrawalDate.Value);
        _entity.AdditionalPayments = (withdrawnBeforeQualifying ? [] : (additionalPayments ?? []).ToList()).ToModels<EnglishAndMathsAdditionalPayment, EnglishAndMathsAdditionalPaymentEntity>();

        _instalments = _entity.Instalments.Select(EnglishAndMathsInstalment.Get).ToList();
        _additionalPayments = _entity.AdditionalPayments.Select(EnglishAndMathsAdditionalPayment.Get).ToList();
    }

    /// <summary>FLP-2287 (option 2): removes instalments and additional payments for delivery periods from the cut-off date onwards.</summary>
    public void RemoveFromCutOff(DateTime cutOffDate)
    {
        _entity.Instalments.RemoveAll(i => !EarningsCutOff.IsRetained(i.AcademicYear, i.DeliveryPeriod, cutOffDate));
        _entity.AdditionalPayments.RemoveAll(p => !EarningsCutOff.IsRetained(p.AcademicYear, p.DeliveryPeriod, cutOffDate));
        _instalments.RemoveAll(i => !EarningsCutOff.IsRetained(i.AcademicYear, i.DeliveryPeriod, cutOffDate));
        _additionalPayments.RemoveAll(p => !EarningsCutOff.IsRetained(p.AcademicYear, p.DeliveryPeriod, cutOffDate));
    }

    public EnglishAndMathsEntity GetEntity()
    {
        return _entity;
    }

    public static EnglishAndMaths Get(EnglishAndMathsEntity model)
    {
        return new EnglishAndMaths(model);
    }

    public bool AreSame(EnglishAndMathsEntity? compare)
    {
        if (compare == null)
            return false;

        return StartDate == compare.StartDate &&
               EndDate == compare.EndDate &&
               Course == compare.Course &&
               LearnAimRef == compare.LearnAimRef &&
               Amount == compare.Amount &&
               CompletionDate == compare.CompletionDate &&
               WithdrawalDate == compare.WithdrawalDate &&
               PauseDate == compare.PauseDate &&
               CombinedFundingAdjustmentPercentage == compare.CombinedFundingAdjustmentPercentage &&
               IsRemoved == compare.IsRemoved &&
               Instalments.AreSame(compare.Instalments) &&
               AdditionalPayments.AreSame(compare.AdditionalPayments);
    }
}