using System.Text.Json;
using Chummer.Run.Contracts.AI;
using System.Collections.Concurrent;

namespace Chummer.Run.AI.Services.Gateway;

public interface IPromptRegistry
{
    void Register(PromptTemplate template);
    PromptTemplate? Resolve(string name, string? version = null);
    IReadOnlyList<PromptTemplate> List();
    PromptRenderResult Render(PromptRenderRequest request);
}

public sealed class PromptRegistry : IPromptRegistry
{
    private readonly ConcurrentDictionary<string, List<PromptTemplate>> _templates = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _seedLock = new();
    private bool _seeded;

    public void Register(PromptTemplate template)
    {
        _templates.AddOrUpdate(
            template.Name,
            static (_, value) => [value],
            static (_, existing, value) =>
            {
                existing.RemoveAll(template => string.Equals(template.Version, value.Version, StringComparison.OrdinalIgnoreCase));
                existing.Add(value);
                existing.Sort((left, right) => string.Compare(right.Version, left.Version, StringComparison.OrdinalIgnoreCase));
                return existing;
            },
            template);
    }

    public PromptTemplate? Resolve(string name, string? version = null)
    {
        EnsureSeeded();

        if (!_templates.TryGetValue(name, out var values) || values.Count == 0)
        {
            return null;
        }

        if (string.Equals(version, "latest", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(version))
        {
            return values[0];
        }

        return values.FirstOrDefault(template => string.Equals(template.Version, version, StringComparison.OrdinalIgnoreCase))
               ?? values[0];
    }

    public IReadOnlyList<PromptTemplate> List() => _templates
        .SelectMany(pair => pair.Value)
        .OrderBy(template => template.Name, StringComparer.OrdinalIgnoreCase)
        .ThenByDescending(template => template.Version)
        .ToList();

    public PromptRenderResult Render(PromptRenderRequest request)
    {
        var template = Resolve(request.TemplateName, request.Version) ?? throw new ArgumentException($"Prompt template '{request.TemplateName}' not found.");

        var rendered = template.Content;
        if (!string.IsNullOrWhiteSpace(request.Inputs))
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, string>>(request.Inputs)
                        ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var valuePair in values)
            {
                rendered = rendered.Replace($"{{{{{valuePair.Key}}}}}", valuePair.Value, StringComparison.Ordinal);
            }
        }

        return new PromptRenderResult(template.Name, template.Version, rendered);
    }

    private void EnsureSeeded()
    {
        if (_seeded)
        {
            return;
        }

        lock (_seedLock)
        {
            if (_seeded)
            {
                return;
            }

            Register(new PromptTemplate(
                Name: "coach.system",
                Version: "1.0.0",
                Persona: "decker_contact",
                Content: "Use evidence and project a concise, actionable recommendation. Inputs: {{query}}"));

            Register(new PromptTemplate(
                Name: "briefcase.template",
                Version: "1.0.0",
                Persona: "editor",
                Content: "Generate a formal in-universe document using heading {{title}} and body {{payload}}."));

            Register(new PromptTemplate(
                Name: "portrait.style",
                Version: "1.0.0",
                Persona: "lore_studio",
                Content: "Style family {{style}} with narrative consistency tokens {{tokens}}."));

            _seeded = true;
        }
    }
}
