# LAN discovery and room checks

Requires .NET 10; no Unity Editor license or NuGet test framework needed.

```powershell
dotnet build Tools/Tests/LanDiscoveryTests.csproj
dotnet Builds/Handoff/Tests/net10.0/LanDiscoveryTests.dll
```

The runner compiles actual Unity-independent discovery and room sources. Its 61 checks cover malformed packets, room expiry, loopback UDP, restart/cleanup and coordinator paths. This does not validate NGO gameplay synchronization or Android hotspot behavior.

For independent discovery, run with `host` and `browser` in separate terminals. A firewall can block broadcasts. Do not change security settings automatically.

Historical Unity command scripts were archived outside the working project. See `Docs/HANDOFF.md` for current runtime acceptance requirements and the external backup.
