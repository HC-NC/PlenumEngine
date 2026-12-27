using System;
using Plenum.Core.Import;
using Plenum.Core.Scene;
using Plenum.Render.Import;

namespace Plenum.App.Workflow;

/// <summary>
/// A raw .glb/.obj model that has been loaded for placement but is waiting for the user to pick
/// a vessel. Disposing releases the imported GPU resources unless the model was taken by a session.
/// </summary>
public sealed class PendingRawImport : IDisposable
{
    private ImportedModel? _model;

    public PendingRawImport(ImportedModel model, string sourcePath, string fileName, ModelFormat format)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        _model = model;
        SourcePath = sourcePath;
        FileName = fileName;
        Format = format;
        Info = new RawModelInfo(fileName, format, model.Bounds);
    }

    public string SourcePath { get; }

    public string FileName { get; }

    public ModelFormat Format { get; }

    public RawModelInfo Info { get; }

    public bool IsModelTaken => _model is null;

    /// <summary>Transfers ownership of the loaded model to the caller (for example a RenderScene).</summary>
    public ImportedModel TakeModel()
    {
        ImportedModel model = _model ?? throw new InvalidOperationException("The pending model has already been consumed.");
        _model = null;
        return model;
    }

    public void Dispose()
    {
        _model?.Dispose();
        _model = null;
    }
}
