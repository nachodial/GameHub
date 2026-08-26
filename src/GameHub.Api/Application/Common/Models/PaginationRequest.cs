namespace GameHub.Application.Common.Models;

public record PaginationRequest(
    int Page,
    int PageSize
);