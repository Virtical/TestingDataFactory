namespace TestingDataFactory.CLI.Abstractions;

internal interface ICommandHandler<in TRequest, TResult>
{
    Task<TResult> HandleAsync(TRequest request, CancellationToken cancellationToken);
}
