using System.Text.Json.Serialization;

namespace TestingDataFactory.Api.Controllers;

public enum ErrorCode
{
    [JsonStringEnumMemberName("UNAUTHORIZED")]
    Unauthorized = 0,
    [JsonStringEnumMemberName("FORBIDDEN")]
    Forbidden = 1,
    [JsonStringEnumMemberName("TOO_MANY_REQUESTS")]
    TooManyRequests = 2,
    [JsonStringEnumMemberName("INTERNAL_ERROR")]
    InternalError = 3,
    [JsonStringEnumMemberName("VALIDATION_ERROR")]
    ValidationError = 10,
    [JsonStringEnumMemberName("EMAIL_TAKEN")]
    EmailTaken = 11,
    [JsonStringEnumMemberName("INVALID_CREDENTIALS")]
    InvalidCredentials = 12,
    [JsonStringEnumMemberName("SPECIFICATION_JOB_NOT_FOUND")]
    SpecificationJobNotFound = 20,
    [JsonStringEnumMemberName("ENUM_SUGGESTIONS_UNAVAILABLE")]
    EnumSuggestionsUnavailable = 21,
    [JsonStringEnumMemberName("PROJECT_NOT_FOUND")]
    ProjectNotFound = 30,
    [JsonStringEnumMemberName("PROJECT_REVISION_CONFLICT")]
    ProjectRevisionConflict = 31,
    [JsonStringEnumMemberName("DATASET_NOT_FOUND")]
    DatasetNotFound = 40,
    [JsonStringEnumMemberName("DATASET_STORAGE_UNAVAILABLE")]
    DatasetStorageUnavailable = 41
}
