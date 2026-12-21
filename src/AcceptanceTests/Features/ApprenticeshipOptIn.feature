Feature: Apprenticeship Opt In

Background:
	Given the opt in start date is 2026-08-01
	And provider 12345678 is the only provider opted in to earnings and payments

Scenario: Apprenticeship is stored without earnings for a provider that has not opted in
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice |
		| 99999999 | 2026-08-05 | 2028-07-31 | 12000      |
	Then the apprenticeship is stored without earnings and flagged as not using earn and pay calc

Scenario: Apprenticeship is stored without earnings when the start date is before the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice |
		| 12345678 | 2026-07-20 | 2028-07-31 | 12000      |
	Then the apprenticeship is stored without earnings and flagged as not using earn and pay calc

Scenario: Draft apprenticeship is enrolled when its start date is corrected from before to after the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice |
		| 12345678 | 2026-07-20 | 2028-07-31 | 12000      |
	And the apprenticeship is stored without earnings and flagged as not using earn and pay calc
	When the draft apprenticeship is submitted again with its start date corrected from 2026-07-20 to 2026-08-05
	Then the apprenticeship has earnings, is flagged as using earn and pay calc and is paid by DAS

Scenario: Draft apprenticeship loses its earnings and is no longer paid by DAS when its start date is corrected from after to before the opt in start date
	Given an apprenticeship has been created as a draft with the following information
		| Ukprn    | StartDate  | EndDate    | TotalPrice |
		| 12345678 | 2026-08-05 | 2028-07-31 | 12000      |
	And the apprenticeship has earnings, is flagged as using earn and pay calc and is paid by DAS
	When the draft apprenticeship is submitted again with its start date corrected from 2026-08-05 to 2026-07-20
	Then the apprenticeship is stored without earnings and flagged as not using earn and pay calc
