using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using TestingDataFactory.Api.Controllers;
using TestingDataFactory.Api.Errors;
using TestingDataFactory.Datasets;

namespace TestingDataFactory.Api.Datasets;

public sealed class DatasetObjectStorage : IDisposable
{
    private readonly AmazonS3Client? client;
    private readonly ILogger<DatasetObjectStorage> logger;

    internal DatasetObjectStorage(IOptions<DatasetStorageOptions> options, ILogger<DatasetObjectStorage> logger)
    {
        this.logger = logger;
        var storage = options.Value;
        Bucket = storage.Bucket;
        if (storage.Enabled)
        {
            client = new AmazonS3Client(new BasicAWSCredentials(storage.AccessKeyId, storage.SecretAccessKey),
                new AmazonS3Config
                {
                    ServiceURL = storage.Endpoint,
                    AuthenticationRegion = storage.Region,
                    ForcePathStyle = true,
                    RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                    ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
                });
        }
    }

    public bool Enabled => client is not null;
    public string Bucket { get; }

    internal async Task UploadAsync(DatasetArtifact artifact, Stream file, CancellationToken token)
    {
        var storage = client ?? throw Unavailable();
        try
        {
            await storage.PutObjectAsync(new PutObjectRequest
            {
                BucketName = artifact.Bucket,
                Key = artifact.ObjectKey,
                ContentType = artifact.ContentType,
                InputStream = file,
                AutoCloseStream = false,
                UseChunkEncoding = false,
            }, token);
        }
        catch (Exception exception) when (!token.IsCancellationRequested &&
                                          exception is AmazonClientException or AmazonServiceException or
                                              HttpRequestException or IOException or OperationCanceledException)
        {
            throw RequestFailed(artifact.Id, "PUT", exception);
        }
    }

    internal async Task<GetObjectResponse?> OpenAsync(DatasetArtifact artifact, CancellationToken token)
    {
        var storage = client ?? throw Unavailable();
        try
        {
            return await storage.GetObjectAsync(artifact.Bucket, artifact.ObjectKey, token);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound &&
                                                  exception.ErrorCode is "NoSuchKey" or "NotFound")
        {
            return null;
        }
        catch (Exception exception) when (!token.IsCancellationRequested &&
                                          exception is AmazonClientException or AmazonServiceException or
                                              HttpRequestException or IOException or OperationCanceledException)
        {
            throw RequestFailed(artifact.Id, "GET", exception);
        }
    }

    public void Dispose() => client?.Dispose();

    private ApiException RequestFailed(Guid id, string method, Exception exception)
    {
        var serviceError = exception as AmazonServiceException;
        logger.LogWarning("Ошибка запроса {Method} к хранилищу для датасета {DatasetId}: {Status} ({ErrorCode})",
            method, id, serviceError?.StatusCode, serviceError?.ErrorCode ?? exception.GetType().Name);
        return Unavailable();
    }

    private static ApiException Unavailable() => new(StatusCodes.Status503ServiceUnavailable,
        ErrorCode.DatasetStorageUnavailable, "Хранилище датасетов недоступно. Попробуйте позже.");
}
