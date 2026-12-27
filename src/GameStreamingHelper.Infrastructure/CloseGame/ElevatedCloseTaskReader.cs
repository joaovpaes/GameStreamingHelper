using System.Runtime.InteropServices;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.CloseGame;

/// <summary>
/// Reads the scheduled task through the Task Scheduler's COM service (late bound, like the closer),
/// without administrator, to see which program it would run before trusting it
/// (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 2).
/// </summary>
public static class ElevatedCloseTaskReader
{
    private const int ExecAction = 0;
    private const int FileNotFound = unchecked((int)0x80070002);
    private const int PathNotFound = unchecked((int)0x80070003);
    private const int AccessDenied = unchecked((int)0x80070005);

    /// <summary>The connected service, or null when this Windows has none.</summary>
    public static object? Connect()
    {
        Type? type = Type.GetTypeFromProgID("Schedule.Service");
        if (type is null)
        {
            return null;
        }

        dynamic? service = Activator.CreateInstance(type);
        service?.Connect();
        return service;
    }

    /// <summary>The registered task, or null when it is not there.</summary>
    public static object? Find(object service) => Find(service, ElevatedCloseContract.TaskName);

    private static object? Find(object service, string name)
    {
        try
        {
            dynamic folder = ((dynamic)service).GetFolder("\\");
            return folder.GetTask(name);
        }
        catch (Exception ex) when (ex.HResult is FileNotFound or PathNotFound)
        {
            // The binder raises FileNotFoundException (or a COMException) for a missing task.
            return null;
        }
    }

    /// <summary>Whether <paramref name="find"/> finds a task. One that Windows does not let this account read (made by another
    /// account, for instance) is there all the same: taking it away is up to the auxiliary, as administrator.</summary>
    public static bool IsThere(Func<object?> find)
    {
        ArgumentNullException.ThrowIfNull(find);

        try
        {
            object? task = find();
            if (task is null)
            {
                return false;
            }

            Marshal.FinalReleaseComObject(task);
            return true;
        }
        catch (Exception ex) when (ex.HResult == AccessDenied)
        {
            return true;
        }
    }

    /// <summary>Which program <paramref name="task"/> runs; <c>Other</c> when it cannot be read.</summary>
    public static ElevatedCloseTaskTarget TargetOf(object task)
    {
        string? path = null;
        try
        {
            object definition = ((dynamic)task).Definition;
            try
            {
                path = ActionPath(definition);
            }
            finally
            {
                Marshal.FinalReleaseComObject(definition);
            }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException)
        {
            // Unreadable means untrusted: it stays null and classifies as Other.
        }

        return ElevatedCloseTaskTargets.Classify(path, WindowsElevatedCloseSetup.InstalledPath);
    }

    /// <summary>The program of a task definition that has exactly one action, a program to run;
    /// null otherwise.</summary>
    public static string? ActionPath(object definition)
    {
        object actions = ((dynamic)definition).Actions;
        try
        {
            if ((int)((dynamic)actions).Count != 1)
            {
                return null;
            }

            // The collection counts from 1.
            object action = ((dynamic)actions)[1];
            try
            {
                return (int)((dynamic)action).Type == ExecAction ? (string?)((dynamic)action).Path : null;
            }
            finally
            {
                Marshal.FinalReleaseComObject(action);
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(actions);
        }
    }

    /// <summary>Whether the task is registered and, if so, which program it runs; and whether the one of the app's old name is
    /// there, by its name alone (docs/adr/0017-fechar-jogo-de-administrador.md, section 10).</summary>
    public static (bool Registered, ElevatedCloseTaskTarget Target, bool OldRegistered) Read()
    {
        object? service = Connect();
        if (service is null)
        {
            return (false, ElevatedCloseTaskTarget.Other, false);
        }

        try
        {
            bool oldRegistered = IsThere(() => Find(service, ElevatedCloseContract.OldTaskName));
            object? task = Find(service);
            if (task is null)
            {
                return (false, ElevatedCloseTaskTarget.Other, oldRegistered);
            }

            try
            {
                return (true, TargetOf(task), oldRegistered);
            }
            finally
            {
                Marshal.FinalReleaseComObject(task);
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(service);
        }
    }
}
