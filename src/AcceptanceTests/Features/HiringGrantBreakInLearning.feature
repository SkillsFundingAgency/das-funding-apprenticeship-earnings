Feature: Hiring grant break in learning

When a break in learning is recorded, hiring grant instalments due after the last day of learning are removed until a return is recorded.
On a return, days in learning before the break count towards days 90 and 365, so due dates after the break move on by its length.

Scenario: Hiring grants are removed when a break with no return starts before the first is due
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key               | Value                                                                        |
		| PauseDate         | 2026-12-28                                                                   |
		| PeriodsInLearning | StartDate:2026-10-01, EndDate:2026-12-28, OriginalExpectedEndDate:2028-09-30 |
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario Outline: The second hiring grant is removed when a break with no return starts between grants
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn   |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | <Ukprn> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key               | Value                                                                        |
		| PauseDate         | 2027-09-29                                                                   |
		| PeriodsInLearning | StartDate:2026-10-01, EndDate:2027-09-29, OriginalExpectedEndDate:2028-09-30 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Examples:
	| Platform | Ukprn    |
	| DAS      | 12345678 |
	| SLD      | 99999999 |

Scenario Outline: Hiring grants are moved by a break in learning before both are due
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn   |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | <Ukprn> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key               | Value                                                                        |
		| PeriodsInLearning | StartDate:2026-10-01, EndDate:2026-10-30, OriginalExpectedEndDate:2028-09-30 |
		| PeriodsInLearning | StartDate:2026-12-11, EndDate:2028-09-30, OriginalExpectedEndDate:2028-09-30 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2027-02-08 |
		| EmployerHiringGrant | 1000   | 2027-11-10 |

Examples:
	| Platform | Ukprn    |
	| DAS      | 12345678 |
	| SLD      | 99999999 |

Scenario: Only the hiring grant due after a break in learning is moved
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key               | Value                                                                        |
		| PeriodsInLearning | StartDate:2026-10-01, EndDate:2026-12-31, OriginalExpectedEndDate:2028-09-30 |
		| PeriodsInLearning | StartDate:2027-02-01, EndDate:2028-09-30, OriginalExpectedEndDate:2028-09-30 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-10-31 |
