namespace TestingDataFactory.Api.Datasets;

internal sealed class DatasetStorageOptions
{
    public const string SectionName = "DatasetStorage";

    public bool Enabled { get; init; }
    public string Endpoint { get; init; } = "https://s3.yandexcloud.net";
    public string Region { get; init; } = "ru-central1";
    public string Bucket { get; init; } = "";
    public string AccessKeyId { get; init; } = "";
    public string SecretAccessKey { get; init; } = "";
}
