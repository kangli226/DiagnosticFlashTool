namespace DiagnosticFlashTool.Core.Algorithms;

/// <summary>管理 BOOT 安全访问步骤使用的 Seed&amp;Key 算法。</summary>
/// <remarks>
/// 算法名不区分大小写。名称为空时解析为注册表中的 <c>AES128_OneFunc</c>。
/// </remarks>
public sealed class SeedKeyAlgorithmRegistry
{
    private readonly Dictionary<string, ISeedKeyAlgorithm> _algorithms = new(StringComparer.OrdinalIgnoreCase);

    public SeedKeyAlgorithmRegistry()
    {
        Register(new Aes128SeedKeyAlgorithm());
    }

    public void Register(ISeedKeyAlgorithm algorithm)
    {
        _algorithms[algorithm.Name] = algorithm;
    }

    public IReadOnlyCollection<string> RegisteredNames => _algorithms.Keys.ToArray();

    public bool IsRegistered(string? name)
    {
        return !string.IsNullOrWhiteSpace(name) && _algorithms.ContainsKey(name);
    }

    public ISeedKeyAlgorithm Resolve(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return _algorithms.TryGetValue(Aes128SeedKeyAlgorithm.AlgorithmName, out var fallback)
                ? fallback
                : throw new NotSupportedException($"Seed/Key 算法未注册：{name}");
        }

        if (_algorithms.TryGetValue(name, out var algorithm))
        {
            return algorithm;
        }

        throw new NotSupportedException($"Seed/Key 算法未注册：{name}");
    }
}
