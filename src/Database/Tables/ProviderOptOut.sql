CREATE TABLE [Domain].[ProviderOptOut]
(
    [Ukprn] BIGINT NOT NULL PRIMARY KEY,
    [EarningsCutOffDate] DATE NOT NULL,
    [OptedOutOn] DATETIME2 NOT NULL,
    [CompletedOn] DATETIME2 NULL
)
