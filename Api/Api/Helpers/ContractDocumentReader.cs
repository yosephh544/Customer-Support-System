using Implementation.DTO.Organizations;
using Implementation.Exceptions;
using Microsoft.AspNetCore.Http;

namespace Api.Helpers;

public static class ContractDocumentReader
{
    public static async Task<ContractDocumentData> ReadAsync(IFormFile? contractDocument)
    {
        if (contractDocument == null)
        {
            throw new BadRequestException("A contract document is required.");
        }

        const long maxFileSizeBytes = 10 * 1024 * 1024;
        if (contractDocument.Length <= 0 || contractDocument.Length > maxFileSizeBytes)
        {
            throw new BadRequestException("Contract document must be non-empty and no larger than 10 MB.");
        }

        await using var memoryStream = new MemoryStream();
        await contractDocument.CopyToAsync(memoryStream);
        return new ContractDocumentData
        {
            Content = memoryStream.ToArray(),
            FileName = contractDocument.FileName,
            ContentType = contractDocument.ContentType
        };
    }
}
