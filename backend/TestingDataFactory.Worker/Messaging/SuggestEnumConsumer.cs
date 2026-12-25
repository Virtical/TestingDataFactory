using MassTransit;
using TestingDataFactory.Contracts;
using TestingDataFactory.Worker.Enums;

namespace TestingDataFactory.Worker.Messaging;

internal sealed class SuggestEnumConsumer(EnumSuggestionService service) : IConsumer<SuggestEnum>
{
    public async Task Consume(ConsumeContext<SuggestEnum> context)
    {
        var result = await service.SuggestAsync(context.Message, context.CancellationToken);
        await context.RespondAsync(result);
    }
}
