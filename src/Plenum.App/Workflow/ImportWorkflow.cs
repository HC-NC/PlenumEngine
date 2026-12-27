using System;
using System.Collections.Generic;
using System.IO;
using Plenum.Core.Archive;
using Plenum.Core.Import;
using Plenum.Core.Scene;
using Plenum.Core.Vessel;
using Plenum.Render.Import;
using Plenum.Render.Scene;
using Plenum.Simulation.Config;

namespace Plenum.App.Workflow;

public enum ImportOutcomeKind
{
    None,
    Opened,
    NeedsVesselChoice,
    Failed,
}

public sealed record ImportNotice(string Message, bool IsWarning);

public sealed class ImportResult
{
    private ImportResult(
        ImportOutcomeKind kind,
        SceneSession? session,
        PendingRawImport? pendingRaw,
        string? errorMessage,
        IReadOnlyList<ImportNotice> notices)
    {
        Kind = kind;
        Session = session;
        PendingRaw = pendingRaw;
        ErrorMessage = errorMessage;
        Notices = notices;
    }

    public ImportOutcomeKind Kind { get; }

    public SceneSession? Session { get; }

    public PendingRawImport? PendingRaw { get; }

    public string? ErrorMessage { get; }

    public IReadOnlyList<ImportNotice> Notices { get; }

    public static ImportResult Opened(SceneSession session, IReadOnlyList<ImportNotice> notices) =>
        new(ImportOutcomeKind.Opened, session ?? throw new ArgumentNullException(nameof(session)), null, null, notices);

    public static ImportResult NeedsVessel(PendingRawImport pending) =>
        new(ImportOutcomeKind.NeedsVesselChoice, null, pending ?? throw new ArgumentNullException(nameof(pending)), null, []);

    public static ImportResult Failed(string message) =>
        new(ImportOutcomeKind.Failed, null, null, message, []);
}

/// <summary>
/// Classifies dropped/startup files, opens .plenum packages, and turns raw .glb/.obj models into
/// manifest-planned scenes once the user picks a vessel.
/// </summary>
public sealed class ImportWorkflow
{
    public ImportResult BeginImport(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return ImportResult.Failed("No file path was supplied.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return ImportResult.Failed($"Invalid file path '{path}'.");
        }

        if (!File.Exists(fullPath))
        {
            return ImportResult.Failed($"File not found: '{path}'.");
        }

        if (SceneArchive.IsZipFile(fullPath))
        {
            return OpenPackage(fullPath);
        }

        string extension = Path.GetExtension(fullPath).ToLowerInvariant();
        ModelFormat format;
        if (extension == ".glb")
        {
            format = ModelFormat.Glb;
        }
        else if (extension == ".obj")
        {
            format = ModelFormat.Obj;
        }
        else if (extension == ".plenum")
        {
            return ImportResult.Failed($"'{Path.GetFileName(fullPath)}' is not a valid .plenum package.");
        }
        else
        {
            return ImportResult.Failed($"Unsupported file '{Path.GetFileName(fullPath)}'. Drop a .glb, .obj, or .plenum file.");
        }

        string fileName = Path.GetFileName(fullPath);
        try
        {
            ImportedModel model = ModelImporter.Load(fullPath);
            return ImportResult.NeedsVessel(new PendingRawImport(model, fullPath, fileName, format));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ImportResult.Failed($"Could not load model '{fileName}': {ex.Message}");
        }
    }

    public ImportResult CompleteRawImport(PendingRawImport pending, VesselType vesselType, SimulationPreset preset, int particleCount)
    {
        ArgumentNullException.ThrowIfNull(pending);
        ArgumentNullException.ThrowIfNull(preset);

        var vessel = new VesselSpec { Type = vesselType };
        SceneManifest manifest;
        try
        {
            manifest = RawImportPlanner.Plan(
                pending.Info,
                vessel,
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                preset.Name,
                particleCount);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ImportResult.Failed($"Could not place '{pending.FileName}': {ex.Message}");
        }

        var notices = new List<ImportNotice>();
        SimulationConfig config;
        SimulationPreset resolvedPreset;
        try
        {
            config = ResolveSimulation(manifest, out resolvedPreset, notices);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return ImportResult.Failed($"Could not configure simulation for '{pending.FileName}': {ex.Message}");
        }

        ImportedModel model = pending.TakeModel();
        RenderScene? scene = new();
        try
        {
            SceneNode node = manifest.Nodes[0];
            scene.AddNode(model, node.Transform.ToMatrix(), node.Behavior, node.Name);
            string displayName = string.IsNullOrWhiteSpace(manifest.Name) ? pending.FileName : manifest.Name;
            SceneSession session = SceneSession.CreateRaw(
                displayName,
                vessel,
                resolvedPreset,
                config,
                scene,
                manifest,
                pending.SourcePath,
                pending.FileName);
            scene = null;

            notices.Add(new ImportNotice(
                $"Imported '{pending.FileName}' into {(vesselType == VesselType.Sphere ? "Sphere" : "Dome with Base")}.",
                false));
            return ImportResult.Opened(session, notices);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            scene?.Dispose();
            if (scene is null)
            {
                model.Dispose();
            }

            return ImportResult.Failed($"Could not prepare '{pending.FileName}': {ex.Message}");
        }
    }

    private static ImportResult OpenPackage(string fullPath)
    {
        string fileName = Path.GetFileName(fullPath);
        ScenePackage? package = null;
        RenderScene? scene = null;
        try
        {
            package = SceneArchive.OpenAsync(fullPath).GetAwaiter().GetResult();
            string manifestDirectory = ResolveManifestDirectory(package);
            scene = RenderScene.LoadFromManifest(package.Manifest, manifestDirectory);

            var notices = new List<ImportNotice>();
            SimulationConfig config = ResolveSimulation(package.Manifest, out SimulationPreset preset, notices);
            string displayName = string.IsNullOrWhiteSpace(package.Manifest.Name)
                ? Path.GetFileNameWithoutExtension(fullPath)
                : package.Manifest.Name;

            SceneSession session = SceneSession.CreatePackage(
                displayName,
                package.Manifest.Vessel,
                preset,
                config,
                scene,
                package.Manifest,
                package);
            scene = null;
            package = null;

            if (session.HasUnknownBehaviors)
            {
                notices.Add(new ImportNotice(
                    "Package uses unknown node behaviors; they are rendered as static.",
                    true));
            }

            return ImportResult.Opened(session, notices);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            scene?.Dispose();
            package?.Dispose();
            return ImportResult.Failed($"Could not open package '{fileName}': {ex.Message}");
        }
    }

    private static string ResolveManifestDirectory(ScenePackage package)
    {
        if (string.IsNullOrEmpty(package.ManifestPrefix))
        {
            return package.RootDirectory;
        }

        string relative = package.ManifestPrefix.Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(package.RootDirectory, relative));
    }

    private static SimulationConfig ResolveSimulation(
        SceneManifest manifest,
        out SimulationPreset preset,
        List<ImportNotice> notices)
    {
        SceneSimulation? simulation = manifest.Simulation;
        string? requestedPreset = simulation?.Preset;
        if (string.IsNullOrWhiteSpace(requestedPreset))
        {
            preset = SimulationPresets.Snowfall;
        }
        else if (!SimulationPresets.TryGet(requestedPreset, out preset))
        {
            preset = SimulationPresets.Snowfall;
            notices.Add(new ImportNotice($"Unknown preset '{requestedPreset}'; using Snowfall.", true));
        }

        SimulationConfig config = preset.Config;
        if (simulation is not null)
        {
            if (simulation.ParticleCount is { } particleCount)
            {
                config = config with { ParticleCount = particleCount };
            }

            if (simulation.Gravity is { } gravity)
            {
                config = config with { Gravity = gravity };
            }

            if (simulation.CurlSpeed is { } curlSpeed)
            {
                config = config with { CurlSpeed = curlSpeed };
            }

            if (simulation.SwirlGain is { } swirlGain)
            {
                config = config with { Rig = config.Rig with { SwirlGain = swirlGain } };
            }
        }

        config = config.Clamp();
        config.Validate();
        return config;
    }
}
