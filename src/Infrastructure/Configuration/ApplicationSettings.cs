using System.Diagnostics.CodeAnalysis;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;

#pragma warning disable CS8618

[ExcludeFromCodeCoverage]
public class ApplicationSettings
{
    public string AzureWebJobsStorage { get; set; }
    public string ServiceBusConnectionString { get; set; }
    public string QueueName { get; set; }
    public string TopicPath { get; set; }
    public string NServiceBusConnectionString { get; set; }
    public string NServiceBusLicense { get; set; }
    public string DbConnectionString { get; set; }
    public string LearningTransportStorageDirectory { get; set; }
    public bool UseWebSockets { get; set; }
    public PaymentsConfiguration PaymentsConfiguration { get; set; }
    public EarningOuterApiConfiguration EarningOuterApiConfiguration { get; set; }
    public ApprenticeshipOptInConfiguration ApprenticeshipOptInConfiguration { get; set; }
}

[ExcludeFromCodeCoverage]
public class ApprenticeshipOptInConfiguration
{
    public DateTime StartDate { get; set; }
    public List<long> EarningsOptedInProviders { get; set; } = [];
    public List<long> PaymentsOptedInProviders { get; set; } = [];

    /// <summary>
    /// FLP-2287 (option 2): day of the month from which an opt-out treats the current month's earnings as present rather than future.
    /// </summary>
    public int OptOutCutOffDay { get; set; } = 20;
}

[ExcludeFromCodeCoverage]
public class EarningOuterApiConfiguration
{
    public string Key { get; set; }
    public string BaseUrl { get; set; }
}

[ExcludeFromCodeCoverage]
public class PaymentsConfiguration
{
    public string PaymentsEndpoint { get; set; }
}
#pragma warning restore CS8618