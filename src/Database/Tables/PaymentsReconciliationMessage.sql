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
    -- When this subscriber processed the event, not when the message was sent to Payments.
    [RecordedDate] DATETIME NOT NULL DEFAULT GETUTCDATE()
)
GO
CREATE INDEX IX_Ukprn_Uln_CourseCode_EarningsGeneratedDate ON Query.[PaymentsReconciliationMessage] (Ukprn, Uln, CourseCode, EarningsGeneratedDate DESC, RecordedDate)
GO
CREATE INDEX IX_Ukprn_RecordedDate ON Query.[PaymentsReconciliationMessage] (Ukprn, RecordedDate)
GO
