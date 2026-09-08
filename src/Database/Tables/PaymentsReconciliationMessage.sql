CREATE TABLE [Query].[PaymentsReconciliationMessage]
(
    [Key] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [Ukprn] BIGINT NOT NULL,
    [LearningKey] UNIQUEIDENTIFIER NOT NULL,
    [EarningsId] UNIQUEIDENTIFIER NOT NULL,
    [TotalAmount] DECIMAL(15,5) NOT NULL,
    [SentToPaymentsDate] DATETIME NOT NULL DEFAULT GETUTCDATE()
)
GO
CREATE INDEX IX_LearningKey_SentToPaymentsDate ON Query.[PaymentsReconciliationMessage] (LearningKey, SentToPaymentsDate DESC) INCLUDE (Ukprn)
GO
CREATE INDEX IX_Ukprn_SentToPaymentsDate ON Query.[PaymentsReconciliationMessage] (Ukprn, SentToPaymentsDate)
GO
