CREATE TABLE [Query].[PaymentsReconciliationMessage]
(
    [Key] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [Ukprn] BIGINT NOT NULL,
    [Uln] BIGINT NOT NULL,
    [CourseCode] NVARCHAR(50) NOT NULL,
    [LearningKey] UNIQUEIDENTIFIER NOT NULL,
    [EarningsId] UNIQUEIDENTIFIER NOT NULL,
    [CourseType] NVARCHAR(50) NOT NULL DEFAULT '',
    [TotalAmount] DECIMAL(15,5) NOT NULL,
    -- NServiceBus's sent time for our event, which is published straight after the send to Payments. Use this for payment window cut-offs.
    [SentDate] DATETIME2 NOT NULL
)
GO
CREATE INDEX IX_Ukprn_LearningKey_CourseCode_SentDate ON Query.[PaymentsReconciliationMessage] (Ukprn, LearningKey, CourseCode, SentDate DESC)
GO
CREATE INDEX IX_Ukprn_SentDate ON Query.[PaymentsReconciliationMessage] (Ukprn, SentDate)
GO
