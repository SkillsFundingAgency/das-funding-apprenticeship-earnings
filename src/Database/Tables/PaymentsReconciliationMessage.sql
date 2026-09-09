CREATE TABLE [Query].[PaymentsReconciliationMessage]
(
    [Key] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [Ukprn] BIGINT NOT NULL,
    [LearningKey] UNIQUEIDENTIFIER NOT NULL,
    [EarningsId] UNIQUEIDENTIFIER NOT NULL,
    [CourseType] NVARCHAR(50) NOT NULL DEFAULT '',
    [TotalAmount] DECIMAL(15,5) NOT NULL,
    -- Timestamp decoded from EarningsId (a UUIDv7-style GUID) via UUIDNext.Tools.UuidDecoder.
    -- This is the same value PV2's GSLEarningsService.CompareTimestamps uses to decide which
    -- EarningsId is authoritative for a (UKPRN, ULN, CourseCode) - i.e. what Payments actually
    -- treats as "current" - so "latest per learning" reconciliation queries must order by this,
    -- not RecordedDate, to match what was really applied downstream.
    [EarningsGeneratedDate] DATETIME NOT NULL,
    -- When this reconciliation subscriber processed the event - not a real "sent to Payments"
    -- timestamp (that would be NServiceBus's Headers.TimeSent on the outbound message, which
    -- this doesn't capture). Useful for "as of when do we have visibility" reporting only.
    [RecordedDate] DATETIME NOT NULL DEFAULT GETUTCDATE()
)
GO
CREATE INDEX IX_LearningKey_EarningsGeneratedDate ON Query.[PaymentsReconciliationMessage] (LearningKey, EarningsGeneratedDate DESC) INCLUDE (Ukprn)
GO
CREATE INDEX IX_Ukprn_RecordedDate ON Query.[PaymentsReconciliationMessage] (Ukprn, RecordedDate)
GO
