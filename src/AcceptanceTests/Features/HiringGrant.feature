Feature: Hiring grant

Employer hiring grant earnings are generated on approval for 16-24 year old learners of non-levy employers
starting on or after 1 October 2026, whether or not the provider is opted in. They are sent to payments for every approved learner.

Scenario: Hiring grant is generated for an approved 16-24 learner of a non-levy employer
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |

Scenario: Hiring grant is generated for an approved learner when the provider has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |

Scenario: Hiring grant is not generated for a levy employer
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: Hiring grant is not generated for a learner starting before 1 October 2026
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-09-30 | 2028-09-29 | 12000      | 22  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: Hiring grant is not generated for a learner aged 25 or over
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 25  |
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: Hiring grant due after a withdrawal is removed
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| WithdrawalDate | 2027-09-29 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Scenario: Hiring grant is moved by a break in learning
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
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

Scenario: Hiring grant is removed when a change of date of birth makes the learner too old
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key         | Value      |
		| DateOfBirth | 2001-10-01 |
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: Hiring grant follows a change of start date
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| PriceStartDate | 2027-01-05 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2027-04-04 |
		| EmployerHiringGrant | 1000   | 2028-01-04 |

Scenario: Hiring grant due after a withdrawal is removed when the provider has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| WithdrawalDate | 2027-09-29 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Scenario: Hiring grant is moved by a break in learning when the provider has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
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

Scenario: Hiring grant is removed when a change of date of birth makes the learner too old when the provider has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key         | Value      |
		| DateOfBirth | 2001-10-01 |
	Then Additional Payments are persisted as follows
		| Type | Amount | DueDate |

Scenario: Hiring grant follows a change of start date when the provider has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Age | Ukprn    |
		| 2026-10-01 | 2028-09-30 | 12000      | 22  | 99999999 |
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key            | Value      |
		| PriceStartDate | 2027-01-05 |
	Then Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2027-04-04 |
		| EmployerHiringGrant | 1000   | 2028-01-04 |

Scenario: Hiring grant is the only earning for a learner who is not a new apprenticeship learner
	Given an apprenticeship learning request is prepared with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the apprenticeship is marked as not a new apprenticeship learner
	And the apprenticeship creation request is submitted
	And the employer is non-levy
	When a LearningApproved event is received for the apprenticeship
	Then the approved apprenticeship has no on-programme earnings and a latest price of 12000
	And Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |

Scenario: Hiring grant stays the only earning after a price change for a learner who is not a new apprenticeship learner
	Given an apprenticeship learning request is prepared with the following information
		| StartDate  | EndDate    | TotalPrice | Age |
		| 2026-10-01 | 2028-09-30 | 12000      | 17  |
	And the apprenticeship is marked as not a new apprenticeship learner
	And the apprenticeship creation request is submitted
	And the employer is non-levy
	And a LearningApproved event is received for the apprenticeship
	When the following on-programme request is sent
		| Key                | Value      |
		| PriceStartDate     | 2027-02-01 |
		| NewTrainingPrice   | 14000      |
		| NewAssessmentPrice | 1000       |
	Then the approved apprenticeship has no on-programme earnings and a latest price of 15000
	And Additional Payments are persisted as follows
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |
