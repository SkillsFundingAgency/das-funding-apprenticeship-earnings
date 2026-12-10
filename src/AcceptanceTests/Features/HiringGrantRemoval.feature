Feature: Hiring grant removal

When a learner is removed, all their hiring grant earnings are removed. When the learner is reinstated, the hiring grant
is calculated again.

Scenario: Hiring grants are removed when a learner is removed
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |
	When the learner is removed
	And the earnings are released to payments
	Then the payments event is sent to pv2 with no earnings for the apprenticeship

Scenario Outline: Hiring grants are calculated again when a removed learner is reinstated
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn   |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | <Ukprn> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And the learner is removed
	When the learner is reinstated
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |

Examples:
	| Platform | Ukprn    |
	| DAS      | 12345678 |
	| SLD      | 99999999 |
