Feature: Hiring grant withdrawal

When a learner is withdrawn, hiring grant instalments due after the last day of learning are removed.

Scenario: Hiring grants are removed when a learner is withdrawn before the first is due
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| WithdrawalDate | 2026-12-28 |
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: A hiring grant due on the day of withdrawal is kept
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| WithdrawalDate | 2026-12-29 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Scenario Outline: The second hiring grant is removed when a learner is withdrawn between grants
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn   |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | <Ukprn> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| WithdrawalDate | 2027-09-29 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Examples:
	| Platform | Ukprn    |
	| DAS      | 12345678 |
	| SLD      | 99999999 |

Scenario: A withdrawal received before approval is applied when the learner is approved
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And the draft apprenticeship is submitted again, withdrawn on 2027-09-29
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
