using System;
using System.IO;
using System.Runtime.InteropServices;

namespace WhoPopped
{
    /// <summary>Finds the planned task that starts a program. Only reads the list of tasks.</summary>
    public static class Tasks
    {
        public static string Find(Owner owner)
        {
            if (owner.Path.Length == 0) return null;
            try
            {
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                service.Connect();
                return Search(service.GetFolder("\\"), owner, 0);
            }
            catch (COMException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string Search(dynamic folder, Owner owner, int depth)
        {
            foreach (dynamic task in folder.GetTasks(1))
            {
                try
                {
                    foreach (dynamic action in task.Definition.Actions)
                        if ((int)action.Type == 0 && Fits((string)action.Path, (string)action.Arguments, owner)) return (string)task.Path;
                }
                catch (COMException) { }
                catch (UnauthorizedAccessException) { }
                catch (FileNotFoundException) { }
            }
            if (depth > 6) return null;
            foreach (dynamic next in folder.GetFolders(0))
            {
                string found = Search(next, owner, depth + 1);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>The same program, and the same arguments if the task has some.</summary>
        public static bool Fits(string path, string arguments, Owner owner)
        {
            if (string.IsNullOrEmpty(path)) return false;
            path = Environment.ExpandEnvironmentVariables(path).Trim().Trim('"');
            bool same = path.IndexOf('\\') >= 0 ? path.Equals(owner.Path, StringComparison.OrdinalIgnoreCase)
                : Path.GetFileNameWithoutExtension(path).Equals(Path.GetFileNameWithoutExtension(owner.Name), StringComparison.OrdinalIgnoreCase);
            if (!same) return false;
            arguments = Environment.ExpandEnvironmentVariables(arguments ?? "").Trim();
            return arguments.Length == 0 || owner.Command.IndexOf(arguments, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
