Feature: Legacy apprenticeships

Apprenticeships approved without the provider having submitted them first come from Learning.
They are stored as approved, and neither that nor later updates calculate any earnings except the employer hiring grant.

Scenario: A legacy apprenticeship is stored without earnings
	Given Learning has created an approved legacy apprenticeship
	When the ApprovedLearningCreated event is received
	Then the legacy apprenticeship is stored as approved without earnings
	And the legacy apprenticeship has the following periods in learning
		| StartDate  | EndDate | OriginalExpectedEndDate |
		| 2026-10-01 |         | 2028-09-30              |
	And no payments event is sent for the legacy apprenticeship

Scenario: A legacy apprenticeship with a break, a withdrawal, care details, a transfer sender and a learner ref is stored in full
	Given Learning has created an approved legacy apprenticeship
	And the legacy apprenticeship has a care leaver with employer consent
	And the legacy apprenticeship has learner ref "L-REF-001"
	And the legacy apprenticeship is funded by account 999
	And the legacy apprenticeship was withdrawn on 2027-08-15
	And the legacy apprenticeship had a break from 2027-02-01 to 2027-02-28 when expected to end on 2028-08-31
	When the ApprovedLearningCreated event is received
	Then the legacy apprenticeship is stored as approved without earnings
	And the legacy apprenticeship has the following periods in learning
		| StartDate  | EndDate    | OriginalExpectedEndDate |
		| 2026-10-01 | 2027-01-31 | 2028-08-31              |
		| 2027-03-01 | 2027-08-15 | 2028-09-30              |
	And no payments event is sent for the legacy apprenticeship

Scenario: A repeated event is ignored
	Given Learning has created an approved legacy apprenticeship
	And the ApprovedLearningCreated event is received
	When the ApprovedLearningCreated event is received again with different details
	Then the legacy apprenticeship is stored as approved without earnings
	And no payments event is sent for the legacy apprenticeship

Scenario: An on-programme update to a legacy apprenticeship is stored without earnings
	Given Learning has created an approved legacy apprenticeship
	And the ApprovedLearningCreated event is received
	When an on-programme update with learning support changes the legacy apprenticeship's price to 9000
	Then the legacy apprenticeship is stored as approved without earnings
	And no payments event is sent for the legacy apprenticeship

Scenario: An English and maths update to a legacy apprenticeship is stored without earnings
	Given Learning has created an approved legacy apprenticeship
	And the ApprovedLearningCreated event is received
	When an English and maths update adds a course with learning support to the legacy apprenticeship
	Then the legacy apprenticeship's English and maths course is stored without earnings
	And no payments event is sent for the legacy apprenticeship

Scenario: A legacy apprenticeship with a non-levy employer earns only the hiring grant
	Given Learning has created an approved legacy apprenticeship
	And the legacy apprenticeship's employer is non-levy
	When the ApprovedLearningCreated event is received
	Then the legacy apprenticeship is stored as approved with only the following additional payments
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |
	And no payments event is sent for the legacy apprenticeship

Scenario: A legacy apprenticeship withdrawn before day 365 earns only the first hiring grant
	Given Learning has created an approved legacy apprenticeship
	And the legacy apprenticeship's employer is non-levy
	And the legacy apprenticeship was withdrawn on 2027-09-29
	When the ApprovedLearningCreated event is received
	Then the legacy apprenticeship is stored as approved with only the following additional payments
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |

Scenario: An on-programme update to a legacy apprenticeship keeps only the hiring grant
	Given Learning has created an approved legacy apprenticeship
	And the legacy apprenticeship's employer is non-levy
	And the ApprovedLearningCreated event is received
	When an on-programme update with learning support changes the legacy apprenticeship's price to 9000
	Then the legacy apprenticeship is stored as approved with only the following additional payments
		| Type                | Amount | DueDate    |
		| EmployerHiringGrant | 1000   | 2026-12-29 |
		| EmployerHiringGrant | 1000   | 2027-09-30 |
	And no payments event is sent for the legacy apprenticeship
