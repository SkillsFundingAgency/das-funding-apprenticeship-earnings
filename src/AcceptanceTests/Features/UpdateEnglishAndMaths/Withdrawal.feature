Feature: English and maths Withdrawal

Scenario: Withdrawal made before end of qualifying period; no earnings generated
	Given an apprenticeship has been created with the following information
		| StartDate  | EndDate    | Price |
		| 2020-08-01 | 2021-10-01 | 7000  |
	And the apprenticeship commitment is approved
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount | WithdrawalDate |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   | 2020-09-10     |
	Then no english and maths earnings are persisted
	And the english and maths earnings history is maintained

Scenario: Withdrawal made after end of qualifying period; only earnings before withdrawal date generated
	Given an apprenticeship has been created with the following information
		| StartDate  | EndDate    | Price |
		| 2020-08-01 | 2021-10-01 | 7000  |
	And the apprenticeship commitment is approved
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount | WithdrawalDate |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   | 2020-09-11     |
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
	And the english and maths earnings history is maintained
	
Scenario: english and maths withdrawal back to start
	Given an apprenticeship has been created with the following information
		| StartDate  | EndDate    | Price |
		| 2020-08-01 | 2021-10-01 | 7000  |
	And the apprenticeship commitment is approved
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount | WithdrawalDate |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   | 2020-8-1       |
	Then no english and maths earnings are persisted
	And the english and maths earnings history is maintained

Scenario Outline: Withdrawal on or after a census date with the qualifying period met; one instalment earned
	Given an apprenticeship has been created with the following information
		| StartDate  | EndDate    | Price |
		| 2026-08-01 | 2027-12-31 | 7000  |
	And the apprenticeship commitment is approved
	And the following english and maths course information is provided
		| StartDate   | EndDate    | Course | LearnAimRef | Amount | WithdrawalDate   |
		| <StartDate> | 2027-05-05 | Maths1 | Maths1      | 400    | <WithdrawalDate> |
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2627         | 6              | Regular |
	And the english and maths earnings history is maintained

	Examples:
		| Description                    | StartDate  | WithdrawalDate |
		| withdrawn on a census date     | 2027-01-17 | 2027-01-31     |
		| withdrawn after a census date  | 2027-01-18 | 2027-02-01     |

Scenario Outline: Withdrawal with the qualifying period not met or no census date reached; no earnings generated
	Given an apprenticeship has been created with the following information
		| StartDate  | EndDate    | Price |
		| 2026-08-01 | 2027-12-31 | 7000  |
	And the apprenticeship commitment is approved
	And the following english and maths course information is provided
		| StartDate   | EndDate    | Course | LearnAimRef | Amount | WithdrawalDate   |
		| <StartDate> | 2027-05-05 | Maths1 | Maths1      | 400    | <WithdrawalDate> |
	Then no english and maths earnings are persisted
	And the english and maths earnings history is maintained

	Examples:
		| Description                                                     | StartDate  | WithdrawalDate |
		| withdrawn on a census date, qualifying period not met           | 2027-01-19 | 2027-01-31     |
		| withdrawn after a census date, qualifying period not met        | 2027-01-20 | 2027-02-01     |
		| withdrawn before a census date, qualifying period not met       | 2027-01-01 | 2027-01-13     |
		| withdrawn before a census date, qualifying period met           | 2027-01-01 | 2027-01-15     |

# Unapproved apprenticeship

Scenario: Unapproved apprenticeship; withdrawal after end of qualifying period recalculates english and maths earnings up to the withdrawal
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	When the english and maths course is withdrawn on 2020-10-15
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
		| Maths1 | 100    | 2021         | 2              | Regular |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; withdrawal before end of qualifying period removes english and maths earnings
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	When the english and maths course is withdrawn on 2020-09-10
	Then no english and maths earnings are persisted
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; withdrawal before end of qualifying period removes english and maths learning support
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course has the following learning support
		| StartDate  | EndDate    |
		| 2020-08-01 | 2020-09-30 |
	When the english and maths course is withdrawn on 2020-09-10
	Then no english and maths earnings are persisted
	And no english and maths learning support earnings are persisted
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; withdrawal after end of qualifying period retains english and maths learning support
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course has the following learning support
		| StartDate  | EndDate    |
		| 2020-08-01 | 2020-09-30 |
	When the english and maths course is withdrawn on 2020-10-15
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
		| Maths1 | 100    | 2021         | 2              | Regular |
	And english and maths learning support earnings are persisted as follows
		| Type            | Amount | DueDate    |
		| LearningSupport | 150    | 2020-08-31 |
		| LearningSupport | 150    | 2020-09-30 |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; english and maths withdrawal date updated recalculates english and maths earnings
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course is withdrawn on 2020-09-10
	When the english and maths withdrawal date is updated to 2020-10-15
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
		| Maths1 | 100    | 2021         | 2              | Regular |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; english and maths withdrawal date updated recalculates english and maths learning support
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course has the following learning support
		| StartDate  | EndDate    |
		| 2020-08-01 | 2020-09-30 |
	And the english and maths course is withdrawn on 2020-09-10
	When the english and maths withdrawal date is updated to 2020-10-15
	Then english and maths learning support earnings are persisted as follows
		| Type            | Amount | DueDate    |
		| LearningSupport | 150    | 2020-08-31 |
		| LearningSupport | 150    | 2020-09-30 |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; english and maths withdrawal removed recalculates english and maths earnings as though it never happened
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course is withdrawn on 2020-10-15
	When the english and maths withdrawal is removed
	Then english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
		| Maths1 | 100    | 2021         | 2              | Regular |
		| Maths1 | 100    | 2021         | 3              | Regular |
		| Maths1 | 100    | 2021         | 4              | Regular |
		| Maths1 | 100    | 2021         | 5              | Regular |
		| Maths1 | 100    | 2021         | 6              | Regular |
		| Maths1 | 100    | 2021         | 7              | Regular |
		| Maths1 | 100    | 2021         | 8              | Regular |
		| Maths1 | 100    | 2021         | 9              | Regular |
		| Maths1 | 100    | 2021         | 10             | Regular |
		| Maths1 | 100    | 2021         | 11             | Regular |
		| Maths1 | 100    | 2021         | 12             | Regular |
		| Maths1 | 100    | 2122         | 1              | Regular |
		| Maths1 | 100    | 2122         | 2              | Regular |
		| Maths1 | 100    | 2122         | 3              | Regular |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved

Scenario: Unapproved apprenticeship; english and maths withdrawal removed recalculates english and maths learning support as though it never happened
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2020-08-01 | 2021-10-01 | 7000       |
	And the following english and maths course information is provided
		| StartDate | EndDate   | Course | LearnAimRef | Amount |
		| 2020-8-1  | 2021-11-1 | Maths1 | Maths1      | 1500   |
	And the english and maths course has the following learning support
		| StartDate  | EndDate    |
		| 2020-08-01 | 2020-09-30 |
	And the english and maths course is withdrawn on 2020-09-10
	When the english and maths withdrawal is removed
	Then english and maths learning support earnings are persisted as follows
		| Type            | Amount | DueDate    |
		| LearningSupport | 150    | 2020-08-31 |
		| LearningSupport | 150    | 2020-09-30 |
	And english and maths instalments are persisted as follows
		| Course | Amount | AcademicYear | DeliveryPeriod | Type    |
		| Maths1 | 100    | 2021         | 1              | Regular |
		| Maths1 | 100    | 2021         | 2              | Regular |
		| Maths1 | 100    | 2021         | 3              | Regular |
		| Maths1 | 100    | 2021         | 4              | Regular |
		| Maths1 | 100    | 2021         | 5              | Regular |
		| Maths1 | 100    | 2021         | 6              | Regular |
		| Maths1 | 100    | 2021         | 7              | Regular |
		| Maths1 | 100    | 2021         | 8              | Regular |
		| Maths1 | 100    | 2021         | 9              | Regular |
		| Maths1 | 100    | 2021         | 10             | Regular |
		| Maths1 | 100    | 2021         | 11             | Regular |
		| Maths1 | 100    | 2021         | 12             | Regular |
		| Maths1 | 100    | 2122         | 1              | Regular |
		| Maths1 | 100    | 2122         | 2              | Regular |
		| Maths1 | 100    | 2122         | 3              | Regular |
	And the english and maths earnings history is maintained
	And the apprenticeship earnings profile is not yet approved
