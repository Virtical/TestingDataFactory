using Microsoft.Extensions.DependencyInjection;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Commands.Check;
using TestingDataFactory.CLI.Commands.FromPrompt;
using TestingDataFactory.CLI.Commands.Generate;
using TestingDataFactory.CLI.Commands.ImportSchema;
using TestingDataFactory.CLI.Commands.Validate;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Presentation;
using TestingDataFactory.Core.Specifications;
using TestingDataFactory.CLI.Configuration;
using TestingDataFactory.SpecificationGeneration.Extraction;
using TestingDataFactory.SpecificationGeneration.Validation;

namespace TestingDataFactory.CLI;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDataForgeCli(this IServiceCollection services, CliEnvironment environment)
    {
        services.AddSingleton(environment);
        services.AddSingleton<CliConfiguration>();
        services.AddSingleton<CommonCliOptions>();
        services.AddSingleton<CliApplication>();
        services.AddSingleton<CliRootCommandFactory>();
        services.AddSingleton<SpecificationParser>();
        services.AddSingleton<SpecificationReader>();
        services.AddSingleton<ICommandHandler<CheckRequest, CheckResult>, CheckHandler>();
        services.AddSingleton<CheckResultWriter>();
        services.AddSingleton<DatasetFileWriter>();
        services.AddSingleton<ICommandHandler<GenerateRequest, GenerateResult>, GenerateHandler>();
        services.AddSingleton<GenerateResultWriter>();
        services.AddSingleton<AtomicTextFileWriter>();
        services.AddSingleton<PromptModelSettingsResolver>();
        services.AddSingleton<ISpecificationResponseExtractor, MarkdownSpecificationResponseExtractor>();
        services.AddSingleton<ISpecificationValidator, CoreSpecificationValidator>();
        services.AddSingleton<IPromptSpecificationGenerator, PromptSpecificationGenerator>();
        services.AddSingleton<IRemoteModelNotice, RemoteModelNotice>();
        services.AddSingleton<ICommandHandler<FromPromptRequest, FromPromptResult>, FromPromptHandler>();
        services.AddSingleton<FromPromptResultWriter>();
        services.AddSingleton<ICliCommand, CheckCommandDefinition>();
        services.AddSingleton<ICliCommand, GenerateCommandDefinition>();
        services.AddSingleton<ICliCommand, ValidateCommandDefinition>();
        services.AddSingleton<ICliCommand, FromPromptCommandDefinition>();
        services.AddSingleton<ICliCommand, ImportSchemaCommandDefinition>();
        return services;
    }
}
