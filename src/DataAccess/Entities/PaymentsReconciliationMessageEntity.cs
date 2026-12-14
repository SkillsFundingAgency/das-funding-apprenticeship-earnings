using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;

[Dapper.Contrib.Extensions.Table("Query.PaymentsReconciliationMessage")]
[Table("PaymentsReconciliationMessage", Schema = "Query")]
public class PaymentsReconciliationMessageEntity
{
    [Dapper.Contrib.Extensions.Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public Guid Key { get; set; }
    public long Ukprn { get; set; }
    public long Uln { get; set; }
    public string CourseCode { get; set; } = null!;
    public Guid LearningKey { get; set; }
    public Guid EarningsId { get; set; }
    public string CourseType { get; set; } = null!;
    [Precision(15, 5)]
    public decimal TotalAmount { get; set; }
    public DateTime EarningsGeneratedDate { get; set; }
    public DateTime RecordedDate { get; set; }

    public List<PaymentsReconciliationPeriodEntity> Periods { get; set; } = null!;
}
