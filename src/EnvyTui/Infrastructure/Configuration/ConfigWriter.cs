using EnvyTui.Abstractions;
using EnvyTui.Domain.Enums;
using EnvyTui.Domain.Models;

namespace EnvyTui.Infrastructure.Configuration;

public sealed class ConfigWriter : IConfigWriter
{
    private readonly ModprobeConfigWriter _modprobeWriter;
    private readonly UdevRulesWriter _udevWriter;
    private readonly XorgConfigWriter _xorgWriter;

    public ConfigWriter(
        ModprobeConfigWriter modprobeWriter,
        UdevRulesWriter udevWriter,
        XorgConfigWriter xorgWriter)
    {
        _modprobeWriter = modprobeWriter;
        _udevWriter = udevWriter;
        _xorgWriter = xorgWriter;
    }

    public async Task ApplyModeAsync(OptimusMode mode, GpuDeviceInfo dGpu, GpuDeviceInfo iGpu, CancellationToken ct = default)
    {
        await _modprobeWriter.WriteAsync(mode, dGpu, iGpu, ct).ConfigureAwait(false);
        await _udevWriter.WriteAsync(mode, dGpu, iGpu, ct).ConfigureAwait(false);
        await _xorgWriter.WriteAsync(mode, dGpu, iGpu, ct).ConfigureAwait(false);
    }

    public async Task RevertAllConfigsAsync(CancellationToken ct = default)
    {
        await _modprobeWriter.RemoveAsync(ct).ConfigureAwait(false);
        await _udevWriter.RemoveAsync(ct).ConfigureAwait(false);
        await _xorgWriter.RemoveAsync(ct).ConfigureAwait(false);
    }
}
