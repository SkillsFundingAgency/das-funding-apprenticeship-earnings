CREATE TABLE [Query].[PaymentsReconciliationPeriod]
(
    [Key] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [MessageKey] UNIQUEIDENTIFIER NOT NULL,
    [EmployerAccountId] BIGINT NOT NULL,
    [AcademicYear] SMALLINT NOT NULL,
    [DeliveryPeriod] TINYINT NOT NULL,
    [EarningType] NVARCHAR(50) NOT NULL,
    [Amount] DECIMAL(15,5) NOT NULL
)
GO
ALTER TABLE Query.[PaymentsReconciliationPeriod]
ADD CONSTRAINT FK_PaymentsReconciliationPeriod_PaymentsReconciliationMessage FOREIGN KEY ([MessageKey]) REFERENCES Query.PaymentsReconciliationMessage ([Key])
GO
CREATE INDEX IX_MessageKey_AcademicYear_DeliveryPeriod ON Query.[PaymentsReconciliationPeriod] (MessageKey, AcademicYear, DeliveryPeriod) INCLUDE (EarningType, Amount)
GO
