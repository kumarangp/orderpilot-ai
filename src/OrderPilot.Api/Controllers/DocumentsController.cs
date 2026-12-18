using Microsoft.AspNetCore.Mvc;
using OrderPilot.Api.Rag;
using OrderPilot.Core.Models;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Controllers;

[ApiController]
[Route("api/documents")]
[Produces("application/json")]
public sealed class DocumentsController(IDocumentService documents) : ControllerBase
{
    /// <summary>Upload a .pdf, .txt or .md file. Returns at once; embedding runs in the background.</summary>
    [HttpPost]
    [RequestSizeLimit(DocumentService.MaxFileBytes + 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<DocumentInfo>> Upload(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var info = await documents.UploadAsync(file.FileName, stream, ct);
        return CreatedAtAction(nameof(List), null, info);
    }

    /// <summary>All documents with their status and how many chunks are embedded.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DocumentInfo>>> List(CancellationToken ct)
        => Ok(await documents.ListAsync(ct));

    /// <summary>Vector search preview: the chunks closest in meaning to a question.</summary>
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<PolicyChunk>>> Search([FromQuery] string q, [FromQuery] int top = 5, CancellationToken ct = default)
        => Ok(await documents.SearchAsync(q, top, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => await documents.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
