namespace DocMind.Application.Documents;

/// <summary>
/// Input do caso de uso "Upload Document". O stream deve ser seekable —
/// o handler lê duas vezes (uma para magic bytes + hash, outra para upload).
/// </summary>
public sealed record UploadDocumentCommand(
    string Filename,
    string ContentType,
    long SizeBytes,
    Stream Content
);

public sealed record UploadDocumentResult(Guid DocumentId);
