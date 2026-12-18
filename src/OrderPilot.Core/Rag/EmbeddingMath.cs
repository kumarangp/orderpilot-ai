using System.Globalization;

namespace OrderPilot.Core.Rag;

public static class EmbeddingMath
{
    /// <summary>Size of the VECTOR column in SQL Server (ai.DocumentChunks.Embedding).</summary>
    public const int Dimensions = 768;

    /// <summary>
    /// Makes a model's embedding fit the VECTOR(768) column.
    /// gemini-embedding-001 returns 3072 numbers by default. It is trained so the FIRST numbers carry
    /// the most meaning (Matryoshka representation), so keeping the first 768 and re-normalising to
    /// length 1 gives a smaller vector that still works for cosine search.
    /// </summary>
    public static float[] FitTo(ReadOnlySpan<float> vector, int dimensions = Dimensions)
    {
        if (vector.Length < dimensions)
            throw new InvalidOperationException($"Embedding has {vector.Length} dimensions; at least {dimensions} are needed.");

        var result = vector[..dimensions].ToArray();
        double sumOfSquares = 0;
        foreach (var x in result) sumOfSquares += (double)x * x;
        var length = Math.Sqrt(sumOfSquares);
        if (length > 0)
            for (var i = 0; i < result.Length; i++) result[i] = (float)(result[i] / length);
        return result;
    }

    /// <summary>SQL Server accepts a vector as JSON text: CAST('[0.1,0.2,...]' AS VECTOR(768)).</summary>
    public static string ToJson(float[] vector) =>
        "[" + string.Join(",", vector.Select(v => v.ToString("G9", CultureInfo.InvariantCulture))) + "]";
}
