using System.Text;
using DiagnosticFlashTool.Core.Algorithms;
using Xunit;

namespace DiagnosticFlashTool.Application.Tests;

/// <summary>验证内置 CRC 算法的标准校验值。</summary>
/// <remarks>
/// 两个实现使用同一 ASCII 测试向量 <c>123456789</c>，各自与对应标准值比较。
/// </remarks>
public sealed class CrcAlgorithmTests
{
    private static readonly byte[] CheckData = Encoding.ASCII.GetBytes("123456789");

    [Fact]
    public void Crc16Dnp_UsesStandardCheckValue()
    {
        Assert.Equal(0xEA82u, new Crc16DnpAlgorithm().Compute(CheckData));
    }

    [Fact]
    public void Crc32_UsesStandardCheckValue()
    {
        Assert.Equal(0xCBF43926u, new Crc32Algorithm().Compute(CheckData));
    }
}
