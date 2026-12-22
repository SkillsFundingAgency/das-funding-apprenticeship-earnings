CREATE TABLE [Domain].[ApprenticeshipEpisode]
(
    [Key] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
	[LearningKey] UNIQUEIDENTIFIER NOT NULL, 
    [Ukprn] BIGINT NOT NULL, 
    [EmployerAccountId] BIGINT NOT NULL, 
    [EmployerType] INT NOT NULL DEFAULT 0,
    [FundingEmployerAccountId] BIGINT NULL, 
    [LegalEntityName] NVARCHAR(255) NOT NULL,
    [TrainingCode] NCHAR(50) NOT NULL,
    [CompletionDate] DATETIME NULL, 
    [AchievementDate] DATETIME NULL, 
    [WithdrawalDate] DATETIME NULL, 
    [PauseDate] DATETIME NULL,
    [FundingBandMaximum] DECIMAL(15,5) NULL,
    [IsRemoved] BIT NOT NULL DEFAULT 0,
    [FundingPlatform] INT NOT NULL DEFAULT 2,
    [FurtherApprovalNeeded] BIT NOT NULL DEFAULT 0,
    [UsingEarnAndPayCalc] BIT NOT NULL DEFAULT 1,
    [LearningType] INT NOT NULL DEFAULT 0
)
GO
ALTER TABLE Domain.ApprenticeshipEpisode
ADD CONSTRAINT FK_ApprenticeshipEpisode_Learning FOREIGN KEY (LearningKey) REFERENCES [Domain].[ApprenticeshipLearning] ([LearningKey])
GO
CREATE INDEX IX_learningKey ON Domain.[ApprenticeshipEpisode] (LearningKey);
GO