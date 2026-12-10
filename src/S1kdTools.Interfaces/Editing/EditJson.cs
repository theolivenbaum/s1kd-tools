// SPDX-License-Identifier: MIT

using System.Text.Json;
using System.Text.Json.Serialization;

namespace S1kdTools.Editing;

/// <summary>
/// The JSON the S1kdTools.Editor browser components read and send: camelCase names, enums as camelCase strings,
/// nulls left out.
/// </summary>
public static class EditJson
{
    /// <summary>Serializer options for the editor's wire shapes.</summary>
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.MakeReadOnly(populateMissingResolver: true);

        return options;
    }
}
