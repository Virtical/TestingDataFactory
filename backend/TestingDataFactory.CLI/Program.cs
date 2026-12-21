using TestingDataFactory.CLI;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddDataForgeCli(new CliEnvironment(Directory.GetCurrentDirectory(), Console.Out, Console.Error));
await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
{
    ValidateOnBuild = true, ValidateScopes = true
});
return await provider.GetRequiredService<CliApplication>().RunAsync(args);
