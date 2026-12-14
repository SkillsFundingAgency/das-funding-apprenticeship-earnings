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
    -- Decoded from EarningsId; PV2 keeps a message only if this is strictly newer than every one it holds for (UKPRN, ULN, CourseCode).
    [EarningsGeneratedDate] DATETIME NOT NULL,
    -- NServiceBus's sent time for our event, which is published straight after the send to Payments. Use this for payment window cut-offs.
    [SentDate] DATETIME NOT NULL
)
GO
CREATE INDEX IX_Ukprn_Uln_CourseCode_EarningsGeneratedDate ON Query.[PaymentsReconciliationMessage] (Ukprn, Uln, CourseCode, EarningsGeneratedDate DESC, SentDate)
GO
CREATE INDEX IX_Ukprn_SentDate ON Query.[PaymentsReconciliationMessage] (Ukprn, SentDate)
GO
