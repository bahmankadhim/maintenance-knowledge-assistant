using Azure.Search.Documents;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Azure.Search.Documents.Models;

namespace Mka.Rag;

// One retrieved chunk, without the vector (we never send 1536 numbers back to the API).
public record SearchHit(string Id, string FileName, int? PageNumber, string Content, double Score);

public class KnowledgeIndex(SearchIndexClient indexClient, string indexName)
{
    public const string VectorProfile = "default-profile";
    private const string Algorithm = "default-hnsw";

    private readonly SearchClient _search = indexClient.GetSearchClient(indexName);

    // Safe to call every time: creates the index once, then only updates it if the schema changed.
    public async Task EnsureIndexAsync(CancellationToken ct = default)
    {
        var index = new SearchIndex(indexName, new FieldBuilder().Build(typeof(DocumentChunk)))
        {
            VectorSearch = new VectorSearch
            {
                Algorithms = { new HnswAlgorithmConfiguration(Algorithm) },
                Profiles = { new VectorSearchProfile(VectorProfile, Algorithm) }
            }
        };
        await indexClient.CreateOrUpdateIndexAsync(index, cancellationToken: ct);
    }

    // MergeOrUpload: same Id overwrites, so a retried run never creates duplicates (idempotent).
    public async Task UploadAsync(IEnumerable<DocumentChunk> chunks, CancellationToken ct = default)
    {
        var options = new IndexDocumentsOptions { ThrowOnAnyError = true }; // default is false: failures would be silent
        await _search.MergeOrUploadDocumentsAsync(chunks, options, ct);
    }

    // Text + vector = hybrid. Text only = keyword (BM25). Vector only = semantic.
    // With both, AI Search merges the two ranked lists with Reciprocal Rank Fusion (RRF).
    public async Task<List<SearchHit>> SearchAsync(
        string? text, ReadOnlyMemory<float>? vector, int size, CancellationToken ct = default)
    {
        var options = new SearchOptions { Size = size };
        options.Select.Add(nameof(DocumentChunk.Id));
        options.Select.Add(nameof(DocumentChunk.FileName));
        options.Select.Add(nameof(DocumentChunk.PageNumber));
        options.Select.Add(nameof(DocumentChunk.Content));

        if (vector is not null)
        {
            options.VectorSearch = new VectorSearchOptions
            {
                Queries =
            {
                new VectorizedQuery(vector.Value)
                {
                    KNearestNeighborsCount = 50, // candidates for RRF; Size decides how many come back
                    Fields = { nameof(DocumentChunk.ContentVector) }
                }
            }
            };
        }

        SearchResults<DocumentChunk> results = await _search.SearchAsync<DocumentChunk>(text, options, ct);

        var hits = new List<SearchHit>();
        await foreach (SearchResult<DocumentChunk> r in results.GetResultsAsync())
        {
            hits.Add(new SearchHit(r.Document.Id, r.Document.FileName,
                r.Document.PageNumber, r.Document.Content, r.Score ?? 0));
        }
        return hits;
    }
}