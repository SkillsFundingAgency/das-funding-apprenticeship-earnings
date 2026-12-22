Feature: Hiring grant eligibility change

When a change of start date (once approved) or of date of birth changes whether a learner is 16-24 on their start date,
the hiring grant is removed, calculated or recalculated and payments are informed. The second instalment is due on day 365,
or on day 242 for a foundation apprenticeship.

Background:
	Given the opt in start date is 2026-08-01
	And provider 12345678 is the only provider opted in to earnings and payments

Scenario Outline: Hiring grant is removed when an approved change of start date makes the learner too old
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 24  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2026-12-29      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	And the following on-programme request is sent
		| Key                     | Value      |
		| PriceStartDate          | 2027-10-01 |
		| FurtherApprovalRequired | true       |
	And the earnings are released to payments
	When an EpisodeApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |
	And the payments event sent to pv2 for the current earnings has the following hiring grant instalments
		| EarningType | AcademicYear | DeliveryPeriod | Amount |

Examples:
	| LearningType             | SecondDueDate |
	| Apprenticeship           | 2027-09-30    |
	| FoundationApprenticeship | 2027-05-30    |

Scenario Outline: Hiring grant is calculated when an approved change of start date makes the learner eligible
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2027-10-01 | 2028-09-30 | 12000      | 25  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And Additional Payments are persisted as follows
		| Type | Amount | DueDate |
	And the following on-programme request is sent
		| Key                     | Value      |
		| PriceStartDate          | 2026-10-01 |
		| FurtherApprovalRequired | true       |
	And the earnings are released to payments
	When an EpisodeApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2026-12-29      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	And the payments event sent to pv2 for the current earnings has the following hiring grant instalments
		| EarningType                 | AcademicYear         | DeliveryPeriod         | Amount |
		| FirstEmployerHiringPayment  | 2627                 | 5                      | 1000   |
		| SecondEmployerHiringPayment | <SecondAcademicYear> | <SecondDeliveryPeriod> | 1000   |

Examples:
	| LearningType             | SecondDueDate | SecondAcademicYear | SecondDeliveryPeriod |
	| Apprenticeship           | 2027-09-30    | 2728               | 2                    |
	| FoundationApprenticeship | 2027-05-30    | 2627               | 10                   |

Scenario Outline: Hiring grant is recalculated when an approved change of start date leaves the learner eligible
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 22  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And the following on-programme request is sent
		| Key                     | Value      |
		| PriceStartDate          | 2027-01-05 |
		| FurtherApprovalRequired | true       |
	And the earnings are released to payments
	When an EpisodeApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2027-04-04      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	And the payments event sent to pv2 for the current earnings has the following hiring grant instalments
		| EarningType                 | AcademicYear         | DeliveryPeriod         | Amount |
		| FirstEmployerHiringPayment  | 2627                 | 9                      | 1000   |
		| SecondEmployerHiringPayment | <SecondAcademicYear> | <SecondDeliveryPeriod> | 1000   |

Examples:
	| LearningType             | SecondDueDate | SecondAcademicYear | SecondDeliveryPeriod |
	| Apprenticeship           | 2028-01-04    | 2728               | 6                    |
	| FoundationApprenticeship | 2027-09-03    | 2728               | 2                    |

Scenario Outline: Hiring grant is removed when a change of date of birth makes the learner too old
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 22  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2026-12-29      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	When the following on-programme request is sent
		| Key         | Value      |
		| DateOfBirth | 2001-10-01 |
	And the earnings are released to payments
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |
	And the payments event sent to pv2 for the current earnings has the following hiring grant instalments
		| EarningType | AcademicYear | DeliveryPeriod | Amount |

Examples:
	| LearningType             | SecondDueDate |
	| Apprenticeship           | 2027-09-30    |
	| FoundationApprenticeship | 2027-05-30    |

Scenario Outline: Hiring grant is calculated when a change of date of birth makes the learner eligible
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 25  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	And Additional Payments are persisted as follows
		| Type | Amount | DueDate |
	When the following on-programme request is sent
		| Key         | Value      |
		| DateOfBirth | 2004-10-01 |
	And the earnings are released to payments
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2026-12-29      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	And the payments event sent to pv2 for the current earnings has the following hiring grant instalments
		| EarningType                 | AcademicYear         | DeliveryPeriod         | Amount |
		| FirstEmployerHiringPayment  | 2627                 | 5                      | 1000   |
		| SecondEmployerHiringPayment | <SecondAcademicYear> | <SecondDeliveryPeriod> | 1000   |

Examples:
	| LearningType             | SecondDueDate | SecondAcademicYear | SecondDeliveryPeriod |
	| Apprenticeship           | 2027-09-30    | 2728               | 2                    |
	| FoundationApprenticeship | 2027-05-30    | 2627               | 10                   |

Scenario Outline: Hiring grant is unchanged when a change of date of birth leaves the learner eligible
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice | Age | LearningType   |
		| 12345678 | 2026-10-01 | 2028-09-30 | 12000      | 22  | <LearningType> |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key         | Value      |
		| DateOfBirth | 2005-10-01 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate         |
		| EmployerHiringGrant | 1000   | 2026-12-29      |
		| EmployerHiringGrant | 1000   | <SecondDueDate> |
	And the earnings sent to payments on approval are still current

Examples:
	| LearningType             | SecondDueDate |
	| Apprenticeship           | 2027-09-30    |
	| FoundationApprenticeship | 2027-05-30    |
