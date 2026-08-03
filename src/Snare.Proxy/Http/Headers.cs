using System.Collections;

namespace Snare.Proxy.Http;

public readonly record struct HeaderField(string Name, string Value); 

public sealed class HeaderCollection(List<HeaderField> headerFields) : IEnumerable<HeaderField>
{
    public int Count { get => headerFields.Count; }
    public bool Contains(string name) => headerFields.Any(field => field.Name.Equals(name, StringComparison.OrdinalIgnoreCase));                                    
    public bool TryGetValues(string name, out IReadOnlyList<string> values) 
    {
        values = GetValues(name);
        
        return values.Count > 0;
    }
    public IReadOnlyList<string> GetValues(string name) => headerFields
            .Where(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Value)
            .ToList();

    public IEnumerator<HeaderField> GetEnumerator()
    {
       for (int i=0; i < headerFields.Count; i++)
        {
            yield return headerFields[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}