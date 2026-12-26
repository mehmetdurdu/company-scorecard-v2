using Mediator;
using Microsoft.EntityFrameworkCore;
using ScoreCard.Application.Abstractions;
using ScoreCard.Application.Customers;
using ScoreCard.Domain.Common;
using ScoreCard.Domain.Jobs;
using ScoreCard.Domain.Users;

namespace ScoreCard.Application.Jobs;

/// <summary>
/// "+ Teklifsiz iş" (Requirement 2): a job with no quote. The customer is an existing one or a new one
/// added on the spot, with the quote form's title rule. <see cref="Amount"/> null means the amount was
/// not a number. Every field error comes back in one answer (Requirement 14).
/// </summary>
public sealed record OpenDirectJob(
    Guid? CustomerId,
    string? NewCustomerTitle,
    string? NewCustomerContact,
    string? Title,
    decimal? Amount,
    DateOnly? StartDate) : ICommand<Result<JobDetailDto>>, IAuthorizedRequest
{
    public const string AmountNotANumber = "Tutar bir sayı olmalı.";

    public static IReadOnlyCollection<Role> AllowedRoles => JobAccess.Writers;
}

public sealed class OpenDirectJobHandler(
    IAppDbContext db, ICurrentUser currentUser, IOrganizationClock clock, IJobNumberAllocator numbers)
    : ICommandHandler<OpenDirectJob, Result<JobDetailDto>>
{
    public async ValueTask<Result<JobDetailDto>> Handle(OpenDirectJob command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var now = await clock.NowAsync(cancellationToken).ConfigureAwait(false);
        if (now is null)
        {
            return Error.NotFound();
        }

        var amount = command.Amount is { } entered ? Money.Create(entered) : Error.Validation("amount", OpenDirectJob.AmountNotANumber);
        var fieldErrors = new[]
            {
                CustomerChoice.CheckFields(command.CustomerId, command.NewCustomerTitle, command.NewCustomerContact),
                Job.CheckFields(command.Title, command.StartDate, now.Today, amount.Error),
            }
            .OfType<Error>()
            .ToList();
        if (Job.Merge(fieldErrors) is { } invalid)
        {
            return invalid;
        }

        var customer = await CustomerChoice.ResolveAsync(
                db, currentUser, command.CustomerId, command.NewCustomerTitle, command.NewCustomerContact, now.Now, cancellationToken)
            .ConfigureAwait(false);
        if (!customer.IsSuccess)
        {
            return customer.Error!;
        }

        var number = await numbers.NextAsync(cancellationToken).ConfigureAwait(false);
        var job = Job.Direct(
            Guid.CreateVersion7(), currentUser.TenantId, number, command.Title, customer.Value.Id, amount.Value, command.StartDate,
            now.Today, now.Now, currentUser.UserId).Value;
        CustomerChoice.AddIfNew(db, customer.Value, currentUser, now.Now);
        db.Jobs.Add(job);
        db.EventLog.Add(JobEvents.Of(job, "job.opened", currentUser, now.Now, new
        {
            number = job.Number,
            sourceQuote = (string?)null,
            customer = job.CustomerId,
            amount = job.ContractAmount.Amount,
            startDate = job.StartDate,
        }));
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException) when (customer.Value.Created is { } newCustomer)
        {
            // Someone added the same customer title in the meantime (unique index): same answer as above.
            var duplicate = await CustomerChoice.DuplicateOfAsync(db, newCustomer.NormalizedTitle, CancellationToken.None).ConfigureAwait(false);
            if (duplicate is null)
            {
                throw;
            }

            return duplicate;
        }

        return (await JobDetails.LoadAsync(db, currentUser, job.Id, now!.Today, cancellationToken).ConfigureAwait(false))!;
    }
}
