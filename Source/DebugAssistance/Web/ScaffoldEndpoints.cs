using System.Net;
using DebugAssistance.HotPatch;
using DebugAssistance.PromptGeneration;
using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Web;

// /api/hotpatch/scaffold routes: generating a patch project through ProjectScaffolder, and the
// project name it would suggest for a target method.
internal static class ScaffoldEndpoints
{
    // POST /api/hotpatch/scaffold: reaches ProjectScaffolder from either hot-patch entry point --
    // Target is whichever method the panel's own target-method picker currently holds (pre-filled
    // from a frame, hand-picked, or left unset), never a separate selection of its own.
    internal static bool ServeScaffold(HttpListenerContext ctx)
    {
        var body = ctx.Request.ReadJson<ScaffoldRequestDto>();
        if (
            body is null
            || string.IsNullOrWhiteSpace(body.DirectoryPath)
            || string.IsNullOrWhiteSpace(body.ProjectName)
        )
        {
            return ctx.Response.WriteJsonError(400, "directoryPath and projectName are required");
        }

        var target = body.Target is { } targetRef
            ? HotPatchEndpoints.ResolveMethod(
                HotPatchEndpoints.ResolveAssemblyByFullName(targetRef.AssemblyFullName),
                targetRef.MetadataToken
            )
            : null;

        ctx.Response.WriteJson(
            ScaffoldProject(body.DirectoryPath, body.ProjectName, target, body.SourceId)
        );
        return true;
    }

    // Shared by ServeScaffold and the MCP scaffold tool. While AI prompt buttons are enabled, the
    // project also gets AgentInstructionsTemplate's CLAUDE.md, plus a DEBUG-TASK.md holding the hot
    // patch prompt for the captured error or probe hit sourceId names (by dedupe key or code), when
    // it names one.
    internal static ScaffoldResultDto ScaffoldProject(
        string directoryPath,
        string projectName,
        MethodBase? target,
        string? sourceId
    )
    {
        var extraFiles = new Dictionary<string, string>();
        if (DebugAssistanceMod.Settings.AiPromptGeneratorEnabled)
        {
            var projectDirectory = ProjectScaffolder.ProjectDirectory(directoryPath, projectName);
            var debugTask = sourceId is null
                ? null
                : BuildDebugTask(sourceId, projectDirectory, target);
            extraFiles[AgentInstructionsTemplate.FileName] = AgentInstructionsTemplate.Build(
                projectName,
                ProjectScaffolder.ExpectedAssemblyPath(projectDirectory, projectName),
                DebugAssistanceMod.Settings.Port.Value,
                hasDebugTask: debugTask is not null,
                FlatpakSandbox.IsCurrent,
                FlatpakSandbox.HostTmpPath
            );
            if (debugTask is not null)
            {
                extraFiles[AgentInstructionsTemplate.DebugTaskFileName] = debugTask;
            }
        }

        var result = ProjectScaffolder.Scaffold(
            directoryPath,
            projectName,
            target,
            context: null,
            extraFiles
        );
        return new ScaffoldResultDto
        {
            Success = result.Success,
            Error = result.Error,
            ProjectDirectory = result.ProjectDirectory,
            ExpectedAssemblyPath = result.ExpectedAssemblyPath,
            AgentFiles = result.Success ? [.. extraFiles.Keys] : [],
        };
    }

    // The error store is checked first, the same as PromptEndpoints.ServeHotPatchDebugPrompt.
    private static string? BuildDebugTask(
        string sourceId,
        string projectDirectory,
        MethodBase? target
    )
    {
        var targetDescription = target is null ? null : HotPatchEndpoints.DescribeMethod(target);
        return ErrorRouteResolver.FindError(DebugAssistanceServer.Entries(), sourceId) is { } error
                ? PromptTemplate.BuildHotPatchPrompt(error, projectDirectory, targetDescription)
            : ProbeRouteResolver.FindHit(ProbesEndpoints.Entries(), sourceId) is { } hit
                ? PromptTemplate.BuildHotPatchPrompt(hit, projectDirectory, targetDescription)
            : null;
    }

    // GET /api/hotpatch/scaffold/suggested-name: the same ProjectScaffolder.SuggestProjectName used
    // by Scaffold itself, so the name shown to the player before they generate a project (and its
    // 40-character truncation) can never drift out of sync with what Scaffold will actually accept.
    internal static bool ServeSuggestScaffoldName(HttpListenerContext ctx)
    {
        var query = ctx.Request.QueryString;
        var assemblyFullName = query["assemblyFullName"];
        var metadataTokenText = query["metadataToken"];

        MethodBase? target = null;
        if (!string.IsNullOrEmpty(assemblyFullName) && !string.IsNullOrEmpty(metadataTokenText))
        {
            if (!int.TryParse(metadataTokenText, out var metadataToken))
            {
                return ctx.Response.WriteJsonError(400, "metadataToken must be an integer");
            }

            target = HotPatchEndpoints.ResolveMethod(
                HotPatchEndpoints.ResolveAssemblyByFullName(assemblyFullName),
                metadataToken
            );
        }

        ctx.Response.WriteJson(
            new SuggestedProjectNameDto
            {
                ProjectName = ProjectScaffolder.SuggestProjectName(target, context: null),
            }
        );
        return true;
    }
}
