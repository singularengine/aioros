using System.IO;
using System.Linq;
using Aioros.Generators.ClientBuild;
using Microsoft.Build.Framework;

namespace Aioros.BuildTasks.ClientLeaks;

/// <summary>
/// Fails a client installer's publish with <c>AIOROS051</c> when the server's code reached it: a library only the
/// references marked <c>Aioros="Server"</c> bring, a type compiled from a server file, a file of the <c>Server/</c>
/// folder or its content under another name, or a resource built from one. An <c>AiorosServerContentAllow</c> item allows
/// one published file to hold the content of the one server file it names.
/// </summary>
public sealed class ClientLeakCheck : Microsoft.Build.Utilities.Task
{
    /// <summary>The publish folder.</summary>
    [Required]
    public string PublishDirectory { get; set; } = string.Empty;

    /// <summary>The app's published assembly.</summary>
    [Required]
    public string AppAssembly { get; set; } = string.Empty;

    /// <summary>The app's portable PDB, when it is not embedded.</summary>
    public string? Symbols { get; set; }

    /// <summary>The project's folder, which server files are relative to.</summary>
    [Required]
    public string ProjectDirectory { get; set; } = string.Empty;

    /// <summary>The files the client build compiled, checked when the app has no PDB.</summary>
    public ITaskItem[] Compiled { get; set; } = [];

    /// <summary>The description of the references: <c>server|library</c> and the assets file's <c>edge|parent|child</c> lines.</summary>
    public ITaskItem[] Boundary { get; set; } = [];

    /// <summary>The files the publish copied, with their <c>RelativePath</c> in the publish folder.</summary>
    public ITaskItem[] Published { get; set; } = [];

    /// <summary>The resources the build embedded, with their <c>ManifestResourceName</c> or <c>LogicalName</c>.</summary>
    public ITaskItem[] Resources { get; set; } = [];

    /// <summary>The project's root namespace, which leads the names of the resources of its <c>Server/</c> folder.</summary>
    public string RootNamespace { get; set; } = string.Empty;

    /// <summary>The <c>AiorosServerContentAllow</c> items: a published file with the server file, its <c>Source</c>, whose content it may hold.</summary>
    public ITaskItem[] ContentAllow { get; set; } = [];

    public override bool Execute()
    {
        if (!File.Exists(AppAssembly))
        {
            Log.LogError(null, "AIOROS051", null, AppAssembly, 0, 0, 0, 0, "The client installer's leak check cannot run: the app's assembly, {0}, is not in the publish folder; a client installer is published as separate files, without PublishSingleFile.", AppAssembly);
            return false;
        }

        var closure = ServerClosure.Parse(Boundary.Select(line => line.ItemSpec));
        var allowances = ServerContentAllowances.From(ContentAllow);
        foreach (var target in allowances.Problems)
        {
            Log.LogError(null, "AIOROS051", null, AppAssembly, 0, 0, 0, 0, "The AiorosServerContentAllow entry for '{0}' must name the server file whose content it allows, as Source=\"Server/...\": an entry allows one published file to hold the content of one server file.", target);
        }

        foreach (var leak in PublishedClient.Leaks(PublishDirectory, AppAssembly, Symbols, Compiled.Select(file => file.GetMetadata("FullPath")).ToList(), ProjectDirectory, closure, ServerItems.From(Published, Resources, RootNamespace), allowances))
        {
            Log.LogError(null, "AIOROS051", null, AppAssembly, 0, 0, 0, 0, leak);
        }

        foreach (var target in allowances.Unused)
        {
            Log.LogWarning(null, "AIOROS051", null, AppAssembly, 0, 0, 0, 0, "The AiorosServerContentAllow entry for '{0}' allows nothing; remove it, so it cannot hide a server file copied there later.", target);
        }

        if (!Log.HasLoggedErrors)
        {
            Log.LogMessage(MessageImportance.High, "Leak check: the client installer in {0} holds no server reference and no server file.", PublishDirectory);
        }

        return !Log.HasLoggedErrors;
    }
}
