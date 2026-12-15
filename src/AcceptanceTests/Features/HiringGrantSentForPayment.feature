Feature: Hiring grant sent for payment

The employer hiring grant is sent to payments on approval for every learner who earns it. A learner paid by DAS has it
alongside their other earnings; any other learner is sent the hiring grant only, with no earnings when there is none.

Background:
	Given the opt in start date is 2026-08-01
	And provider 12345678 is the only provider opted in to earnings and payments

Scenario: Hiring grant is sent alongside the other earnings when the provider is opted in to earnings and payments
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the payments event sent to pv2 has both hiring grant instalments
	And the payments event sent to pv2 also has on-programme and incentive earnings

Scenario: Only the hiring grant is sent when the provider is opted in to earnings but not payments
	Given provider 12345678 is opted in to earnings but not payments
	And an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the payments event sent to pv2 has both hiring grant instalments
	And the payments event sent to pv2 has no earnings other than the hiring grant
	And the payments event sent to pv2 has zero instalment and completion figures

Scenario: Only the hiring grant is sent when the provider is not opted in
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age |
		| 99999999 | 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the payments event sent to pv2 has both hiring grant instalments
	And the payments event sent to pv2 has no earnings other than the hiring grant
	And the payments event sent to pv2 has zero instalment and completion figures

Scenario: The hiring grant is sent for the receiving employer when funded by a levy transfer
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age |
		| 99999999 | 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the employer is non-levy
	And the apprenticeship is funded by a levy transfer from another employer
	When a LearningApproved event is received for the apprenticeship
	Then the hiring grant in the payments event sent to pv2 is for the receiving employer, funded by the sending employer

Scenario: A learner not paid by DAS with no hiring grant is still sent to payments, with no earnings
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age |
		| 99999999 | 2026-10-01 | 2028-09-30 | 12000      | 30  |
	When a LearningApproved event is received for the apprenticeship
	Then the payments event is sent to pv2 with no earnings

Scenario: Hiring grant for a foundation apprenticeship is sent on day 90 and day 242 with the foundation apprenticeship learning type
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType             |
		| 12345678 | 2026-10-01 | 2027-09-30 | 12000      | 17  | FoundationApprenticeship |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the payments event sent to pv2 has both foundation apprenticeship hiring grant instalments
	And the payments event sent to pv2 has a learning type of FoundationApprenticeship

Scenario: Hiring grant for a foundation apprenticeship is sent with the foundation apprenticeship learning type when the provider is not opted in
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType             |
		| 99999999 | 2026-10-01 | 2027-09-30 | 12000      | 17  | FoundationApprenticeship |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the payments event sent to pv2 has both foundation apprenticeship hiring grant instalments
	And the payments event sent to pv2 has no earnings other than the hiring grant
	And the payments event sent to pv2 has a learning type of FoundationApprenticeship
