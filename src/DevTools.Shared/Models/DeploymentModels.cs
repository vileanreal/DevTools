namespace DevTools.Shared.Models;

public static class DeploymentModes
{
    public const string Partial = "partial";
    public const string Full = "full";
    public static bool IsValid(string? mode) => mode is Partial or Full;
}

public static class DeploymentPackageStatuses
{
    public const string Uploaded = "Uploaded";
    public const string Deploying = "Deploying";
    public const string Deployed = "Deployed";
    public const string Failed = "Failed";
    public const string Restored = "Restored";
    public const string RollingBack = "RollingBack";
    public const string RolledBack = "RolledBack";
    public const string Interrupted = "Interrupted";
}

/// <summary>Kinds of package history events.</summary>
public static class DeploymentEventKinds
{
    public const string Uploaded = "Uploaded";
    public const string DeployStarted = "DeployStarted";
    public const string Deployed = "Deployed";
    public const string DeployFailed = "DeployFailed";
    public const string Restored = "Restored";
    public const string RollbackStarted = "RollbackStarted";
    public const string RolledBack = "RolledBack";
    public const string RollbackFailed = "RollbackFailed";
    public const string Interrupted = "Interrupted";
    public const string DeployCancelled = "DeployCancelled";
    public const string RollbackCancelled = "RollbackCancelled";
}

public sealed record DeploymentEventDto(string Kind, DateTimeOffset At, string? Detail);

/// <summary>What an uploaded package contains, per matched module.</summary>
public sealed record DeploymentPackageFile(string Path, long Size);
public sealed record DeploymentPackageModuleContents(string FolderName, string? ModuleName, IReadOnlyList<DeploymentPackageFile> Files, bool Truncated);
public sealed record DeploymentPackageContents(int PackageId, IReadOnlyList<DeploymentPackageModuleContents> Modules);

public sealed record DeploymentModuleDto(int Id, int SystemId, string Name, string TargetPath, string? AppPoolName, string? ServiceName, string? DefaultExclusions, string? VersionFile = null);
public sealed record DeploymentSystemDto(int Id, string Name, string? BackupDirectory, string EffectiveBackupDirectory, string? PackageDirectory, string EffectivePackageDirectory, IReadOnlyList<DeploymentModuleDto> Modules, bool RequireVersionChange = false, string BackupFormat = DeploymentBackupFormats.Zip);
public sealed record SaveDeploymentSystemRequest(string? Name, string? BackupDirectory, string? PackageDirectory = null, bool RequireVersionChange = false, string? BackupFormat = null);

/// <summary>
/// Format of the backup written before each deployment: a plain folder (fastest, no compression), .zip (the default:
/// fast and compact) or .7z (SharpCompress' non-solid writer is much slower and often larger than .zip).
/// </summary>
public static class DeploymentBackupFormats
{
    public const string Folder = "folder";
    public const string Zip = "zip";
    public const string SevenZip = "7z";
    public static readonly IReadOnlyList<string> All = [Folder, Zip, SevenZip];
    public static bool IsValid(string? format) => format is Folder or Zip or SevenZip;
    /// <summary>Unknown or empty values fall back to .zip.</summary>
    public static string Normalize(string? format) => format?.Trim().TrimStart('.').ToLowerInvariant() switch
    {
        SevenZip => SevenZip,
        Folder => Folder,
        _ => Zip
    };
    /// <summary>The format of an existing backup, from its name: .zip, .7z, otherwise a folder.</summary>
    public static string FromPath(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".zip" => Zip,
        ".7z" => SevenZip,
        _ => Folder
    };
    /// <summary>A backup is a file (.zip/.7z) or a folder.</summary>
    public static bool Exists(string? path) => path is not null && (File.Exists(path) || Directory.Exists(path));
}
public sealed record SaveDeploymentModuleRequest(string? Name, string? TargetPath, string? AppPoolName, string? ServiceName, string? DefaultExclusions, string? VersionFile = null);

/// <summary>
/// The main file's version in a package compared with the one on the server. <see cref="Blocking"/> is set when the
/// system requires a new version and this module can't be deployed; <see cref="Message"/> explains either case.
/// </summary>
public sealed record DeploymentVersionCheck(
    int ModuleId,
    string ModuleName,
    string VersionFile,
    string? PackageVersion,
    string? ServerVersion,
    string State,
    bool Blocking,
    string Message);

public static class DeploymentVersionStates
{
    public const string Newer = "newer";
    public const string Older = "older";
    public const string Same = "same";
    public const string FirstDeploy = "first-deploy";
    public const string NotInPackage = "not-in-package";
    public const string Unreadable = "unreadable";
}

/// <summary>One top-level module folder found in an uploaded package.</summary>
public sealed record DeploymentPackageModule(string FolderName, int? ModuleId, string? ModuleName, int FileCount, long TotalBytes);

public sealed record DeploymentPackageAnalysis(
    string? WrapperFolder,
    IReadOnlyList<DeploymentPackageModule> Modules,
    IReadOnlyList<string> UnmatchedFolders,
    int IgnoredRootFiles,
    long TotalUncompressedBytes);

public sealed record DeploymentPackageDto(
    int Id,
    int SystemId,
    string FileName,
    string? Description,
    long SizeBytes,
    DateTimeOffset UploadedAt,
    string Status,
    DeploymentPackageAnalysis Analysis,
    string? BackupFileName,
    DateTimeOffset? DeployedAt,
    DateTimeOffset? RolledBackAt,
    string? Error,
    bool CanDeploy,
    bool CanRollback,
    string? RollbackBlockedReason,
    string? RollbackWarning,
    IReadOnlyList<DeploymentEventDto> Events);

public sealed record DeployModuleOption(int ModuleId, string? Mode, string? Exclusions);

/// <summary>Preview of what deploying one module will do. Action: new, replace, excluded, delete or keep.</summary>
public sealed record DeploymentFilePreviewRequest(int ModuleId, string? Mode, string? Exclusions);
public sealed record DeploymentFileChange(string Path, string Action, long Size);
public sealed record DeploymentFilePreview(
    int ModuleId,
    string? Mode,
    int NewCount,
    int ReplaceCount,
    int ExcludedCount,
    int DeleteCount,
    int KeepCount,
    bool Truncated,
    IReadOnlyList<DeploymentFileChange> Files);
public sealed record DeployPackageRequest(IReadOnlyList<DeployModuleOption>? Modules, bool AutoRestore = true);

public sealed record DeploymentStepDto(string Key, string Label, string Status, string? Detail);
public sealed record DeploymentLogLine(DateTimeOffset At, string Level, string Message);

public sealed record DeploymentJobStatus(
    string JobId,
    int SystemId,
    int PackageId,
    string Kind,
    string Status,
    IReadOnlyList<DeploymentStepDto> Steps,
    IReadOnlyList<DeploymentLogLine> Log,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? Error,
    string? BackupFileName,
    bool CanCancel = false,
    bool CancelRequested = false);

/// <summary>Written into every backup and stored with the package so a deployment can be rolled back.</summary>
public sealed record DeploymentManifest(
    int PackageId,
    string PackageFileName,
    DateTimeOffset CreatedAt,
    IReadOnlyList<DeploymentManifestModule> Modules);

public sealed record DeploymentManifestModule(
    int ModuleId,
    string ModuleName,
    string TargetPath,
    string Mode,
    string? Exclusions,
    string? AppPoolName,
    string? ServiceName,
    IReadOnlyList<string> BackedUpFiles,
    IReadOnlyList<string> AddedFiles);
