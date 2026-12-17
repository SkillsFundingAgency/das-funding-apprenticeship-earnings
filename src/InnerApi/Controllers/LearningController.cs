using Microsoft.AspNetCore.Mvc;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.RemoveLearnerCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateEnglishAndMathsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.InnerApi.Controllers;

[ApiController]
[Route("learning")]
public class LearningController: ControllerBase
{
    private readonly ILogger<LearningController> _logger;
    private readonly ICommandDispatcher _commandDispatcher;

    public LearningController(ILogger<LearningController> logger, ICommandDispatcher commandDispatcher)
    {
        _logger = logger;
        _commandDispatcher = commandDispatcher;
    }

    [HttpPost]
    public async Task<IActionResult> CreateUnapprovedApprenticeshipLearning(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        _logger.LogInformation("Received request to create unapproved apprenticeship learning {learningKey}", request?.LearningKey);

        try
        {
            var command = new CreateUnapprovedApprenticeshipLearningCommand(request);
            await _commandDispatcher.Send(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating unapproved apprenticeship learning {learningKey}", request?.LearningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully created unapproved apprenticeship learning {learningKey}", request?.LearningKey);
        return Ok();
    }

    [Route("{learningKey}/english-and-maths")]
    [HttpPut]
    public async Task<IActionResult> SaveMathsAndEnglish(Guid learningKey, UpdateEnglishAndMathsRequest saveMathsAndEnglishRequest)
    {
        _logger.LogInformation("Received request to update english and maths for apprenticeship {learningKey}", learningKey);
        UpdateEnglishAndMathsResult result;
        try
        {
            var command = new UpdateEnglishAndMathsCommand(learningKey, saveMathsAndEnglishRequest);
            result = await _commandDispatcher.Send<UpdateEnglishAndMathsCommand, UpdateEnglishAndMathsResult>(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating english and maths for apprenticeship {learningKey}", learningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully updated english and maths for apprenticeship {learningKey}", learningKey);
        return Ok(result);
    }

    [Route("{learningKey}/on-programme")]
    [HttpPut]
    public async Task<IActionResult> UpdateOnProgramme(Guid learningKey, UpdateOnProgrammeRequest updateOnProgrammeRequest)
    {
        _logger.LogInformation("Received request to update on-programme for apprenticeship {learningKey}", learningKey);
        UpdateOnProgrammeResult result;
        try
        {
            var command = new UpdateOnProgrammeCommand(learningKey, updateOnProgrammeRequest);
            result = await _commandDispatcher.Send<UpdateOnProgrammeCommand, UpdateOnProgrammeResult>(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating on-programme for apprenticeship {learningKey}", learningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully updated on-programme for apprenticeship {learningKey}", learningKey);
        return Ok(result);
    }

    [Route("{learningKey}/release-earnings")]
    [HttpPost]
    public async Task<IActionResult> ReleaseEarnings(Guid learningKey, ReleaseEarningsRequest request)
    {
        _logger.LogInformation("Received request to release earnings for apprenticeship {LearningKey}", learningKey);
        try
        {
            var command = new ReleaseEarningsCommand(learningKey, request);
            await _commandDispatcher.Send<ReleaseEarningsCommand>(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating on-programme for apprenticeship {LearningKey}", learningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully updated on-programme for apprenticeship {LearningKey}", learningKey);
        return Ok();
    }

    /// <summary>
    /// FLP-2287 spike (option 2): removes the earnings of a learning from its provider's cut-off date onwards (set by the provider opt-out). Payments are told the earnings
    /// that remain, and a learning with nothing left is hard deleted. Safe to repeat, as an unknown learning is ignored.
    /// </summary>
    [Route("{learningKey}/opt-out")]
    [HttpPost]
    public async Task<IActionResult> OptOutLearning(Guid learningKey, OptOutLearningRequest request)
    {
        _logger.LogInformation("Received request to opt out learning {LearningKey} for provider {Ukprn}", learningKey, request?.Ukprn);

        try
        {
            await _commandDispatcher.Send(new OptOutLearningCommand(learningKey, request!));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error opting out learning {LearningKey}", learningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully opted out learning {LearningKey}", learningKey);
        return Ok();
    }

    [Route("{learningKey}")]
    [HttpDelete]
    public async Task<IActionResult> RemoveLearner(Guid learningKey)
    {
        _logger.LogInformation("Received request to remove learner {learningKey}", learningKey);

        try
        {
            var command = new RemoveLearnerCommand(learningKey);
            await _commandDispatcher.Send(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing learner {learningKey}", learningKey);
            return StatusCode(500);
        }

        _logger.LogInformation("Successfully removed learner {learningKey}", learningKey);
        return Ok();
    }
}
