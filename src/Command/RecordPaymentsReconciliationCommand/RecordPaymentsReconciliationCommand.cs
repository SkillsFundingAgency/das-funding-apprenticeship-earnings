using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.RecordPaymentsReconciliationCommand;

public class RecordPaymentsReconciliationCommand : ICommand
{
    public RecordPaymentsReconciliationCommand(CalculateGrowthAndSkillsPayments paymentsCommand)
    {
        PaymentsCommand = paymentsCommand;
    }

    public CalculateGrowthAndSkillsPayments PaymentsCommand { get; }
}
