using System.Net;
using DebugAssistance.Capture;
using DebugAssistance.Decompilation;
using DebugAssistance.HotPatch;
using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Web;

// GET /api/errors and GET /api/errors/{dedupeKey}: the captured-error list and a single
// error's full frame/patch detail; DELETE /api/errors/{dedupeKey} and DELETE /api/errors
// dismiss a single entry or clear the whole store; plus the DTO-shaping helpers reused by
// DecompileEndpoints' frame/patch responses.
internal static class ErrorsEndpoints
{
    internal static bool ServeErrorList(HttpListenerContext ctx)
    {
        var entries = DebugAssistanceServer.Entries();
        ctx.Response.WriteJson(
            new ErrorListResponseDto
            {
                Errors = [.. entries.OrderByDescending(e => e.LastSeen).Select(ToListEntryJson)],
            }
        );
        return true;
    }

    internal static ErrorListEntryDto ToListEntryJson(CapturedError error) =>
        new()
        {
            DedupeKey = error.DedupeKey,
            Code = error.Code,
            ErrorTypeName = error.ErrorTypeName,
            Message = error.Message,
            OccurrenceCount = error.OccurrenceCount,
            FirstSeen = error.FirstSeen.ToIsoString(),
            LastSeen = error.LastSeen.ToIsoString(),
            HarmonyRefHash = error.HarmonyRefHash,
            TopFrameModName = error.Frames.Count > 0 ? error.Frames[0].ResolvedModName : null,
        };

    internal static bool ServeErrorDetail(HttpListenerContext ctx, string dedupeKey)
    {
        if (
            ErrorRouteResolver.FindError(DebugAssistanceServer.Entries(), dedupeKey)
            is not { } error
        )
        {
            return ctx.Response.WriteJsonError(404, "Error not found");
        }

        ctx.Response.WriteJson(ToDetailJson(error));
        return true;
    }

    internal static ErrorDetailDto ToDetailJson(CapturedError error) =>
        new()
        {
            DedupeKey = error.DedupeKey,
            Code = error.Code,
            ErrorTypeName = error.ErrorTypeName,
            Message = error.Message,
            RawStackTrace = error.RawStackTrace,
            OccurrenceCount = error.OccurrenceCount,
            FirstSeen = error.FirstSeen.ToIsoString(),
            LastSeen = error.LastSeen.ToIsoString(),
            HarmonyRefHash = error.HarmonyRefHash,
            Frames = [.. error.Frames.Select(ToFrameJson)],
            InnerCauses = [.. error.InnerCauses.Select(ToCauseJson)],
        };

    internal static bool ServeDeleteError(HttpListenerContext ctx, string dedupeKey)
    {
        if (!DebugAssistanceMod.CaptureStore.Remove(dedupeKey))
        {
            return ctx.Response.WriteJsonError(404, "Error not found");
        }

        ctx.Response.WriteJson(new DeleteResultDto { Deleted = true });
        return true;
    }

    internal static bool ServeClearErrors(HttpListenerContext ctx)
    {
        var clearedCount = DebugAssistanceMod.CaptureStore.Clear();
        ctx.Response.WriteJson(new ClearErrorsResultDto { ClearedCount = clearedCount });
        return true;
    }

    internal static ErrorCauseDto ToCauseJson(CapturedExceptionCause cause) =>
        new()
        {
            ErrorTypeName = cause.ErrorTypeName,
            Message = cause.Message,
            RawStackTrace = cause.RawStackTrace,
            Frames = [.. cause.Frames.Select(ToFrameJson)],
        };

    internal static FrameDto ToFrameJson(CapturedStackFrame frame, int index)
    {
        string? displayName = null;
        BrowsedMethodDto? patchTarget = null;
        if (
            FrameDecompiler.TryResolveMethodForDecompile(
                frame.Assembly,
                frame.ResolvedAssemblyShortName,
                frame.DeclaringTypeName,
                frame.MethodName,
                out var method,
                out var assembly,
                out _,
                out _
            )
        )
        {
            displayName = CSharpTypeFormatter.DescribeMethod(method);
            patchTarget = method.DeclaringType is { } declaringType
                ? HotPatchEndpoints.ToDto(new BrowsedMethod(assembly, declaringType, method))
                : null;
        }

        return new FrameDto
        {
            Index = index,
            RawText = frame.RawText,
            DeclaringTypeName = frame.DeclaringTypeName,
            MethodName = frame.MethodName,
            DisplayName = displayName,
            FileName = frame.FileName,
            LineNumber = frame.LineNumber,
            ColumnNumber = frame.ColumnNumber,
            IlOffset = frame.IlOffset,
            ResolvedModName = frame.ResolvedModName,
            ResolvedAssemblyShortName = frame.ResolvedAssemblyShortName,
            Patches = [.. frame.Patches.Select(ToPatchJson)],
            PatchTarget = patchTarget,
        };
    }

    internal static PatchDto ToPatchJson(CapturedPatchFrame patch, int index) =>
        new()
        {
            Index = index,
            OwnerModId = patch.OwnerModId,
            PatchKind = patch.PatchKind,
            DeclaringTypeName = patch.DeclaringTypeName,
            MethodName = patch.MethodName,
            DisplayName = patch.Method is { } method
                ? CSharpTypeFormatter.DescribeMethod(method)
                : null,
        };
}
