using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;

[Dapper.Contrib.Extensions.Table("Query.PaymentsReconciliationPeriod")]
[Table("PaymentsReconciliationPeriod", Schema = "Query")]
public class PaymentsReconciliationPeriodEntity
{
    [Dapper.Contrib.Extensions.Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public Guid Key { get; set; }
    public Guid MessageKey { get; set; }
    public long EmployerAccountId { get; set; }
    public short AcademicYear { get; set; }
    public byte DeliveryPeriod { get; set; }
    public string EarningType { get; set; } = null!;
    [Precision(15, 5)]
    public decimal Amount { get; set; }
}
