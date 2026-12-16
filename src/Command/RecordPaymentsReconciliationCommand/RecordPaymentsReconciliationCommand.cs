using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.RecordPaymentsReconciliationCommand;

public class RecordPaymentsReconciliationCommand : ICommand
{
    public RecordPaymentsReconciliationCommand(CalculateGrowthAndSkillsPayments paymentsCommand, DateTime sentDate)
    {
        PaymentsCommand = paymentsCommand;
        SentDate = sentDate;
    }

    public CalculateGrowthAndSkillsPayments PaymentsCommand { get; }
    public DateTime SentDate { get; }
}
