using System.CommandLine;

namespace TestingDataFactory.CLI.Abstractions;

internal interface ICliCommand
{
    Command Create();
}
