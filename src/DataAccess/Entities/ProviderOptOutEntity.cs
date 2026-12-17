using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;

/// <summary>
/// FLP-2287 (option 2): records that a provider has opted out of the earnings calculation, and the date from which its earnings are removed.
/// </summary>
[Dapper.Contrib.Extensions.Table("Domain.ProviderOptOut")]
[Table("ProviderOptOut", Schema = "Domain")]
public class ProviderOptOutEntity
{
    [Key]
    public long Ukprn { get; set; }

    /// <summary>Earnings for delivery periods starting on or after this date (always the first of a month) have been removed.</summary>
    public DateTime EarningsCutOffDate { get; set; }

    public DateTime OptedOutOn { get; set; }

    /// <summary>Set once every learning for the provider has been processed. Providers without it are still outstanding.</summary>
    public DateTime? CompletedOn { get; set; }
}
