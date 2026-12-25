namespace TestingDataFactory.Projects;

public sealed class InvalidProjectSnapshotException(Exception innerException)
    : Exception("Снимок проекта содержит данные, которые нельзя сохранить.", innerException);
