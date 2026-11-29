using System.Text.Json;
using System.Text.Json.Serialization;

namespace Guara.Core;

/// <summary>
/// Serialização JSON gerada em tempo de compilação.
///
/// Sem isto o <see cref="JsonSerializer"/> usa reflexão, que o trimming
/// remove — o programa compila, publica e só quebra quando alguém tenta
/// restaurar um arquivo da toca, com um erro que não aponta para a causa.
/// Como o executável tem 166 MB e trimming é o caminho óbvio para encolher,
/// é cedo demais para deixar essa armadilha montada.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ItemQuarentena))]
public partial class JsonDoGuara : JsonSerializerContext;
