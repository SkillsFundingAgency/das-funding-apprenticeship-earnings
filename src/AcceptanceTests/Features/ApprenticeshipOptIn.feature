Feature: Apprenticeship Opt In

Scenario: Apprenticeship earnings are not created for a provider that has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice | Ukprn    |
		| 2025-08-01 | 2027-07-31 | 12000      | 99999999 |
	Then no apprenticeship earnings profile is created

Scenario: Apprenticeship earnings are not created when the start date is before the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2015-08-01 | 2017-07-31 | 12000      |
	Then no apprenticeship earnings profile is created

Scenario: Draft apprenticeship is paid by DAS when its start date is corrected from before to after the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2017-08-01 | 2020-07-31 | 12000      |
	When the draft apprenticeship is submitted again with its start date corrected from 2017-08-01 to 2018-08-01
	Then the apprenticeship has earnings and is paid by DAS

Scenario: Draft apprenticeship is removed and no longer paid by DAS when its start date is corrected from after to before the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| StartDate  | EndDate    | TotalPrice |
		| 2018-08-01 | 2020-07-31 | 12000      |
	And the apprenticeship has earnings and is paid by DAS
	When the draft apprenticeship is submitted again with its start date corrected from 2018-08-01 to 2017-08-01
	Then the apprenticeship is removed and is not paid by DAS
