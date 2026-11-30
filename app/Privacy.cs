using System;
using System.Text.RegularExpressions;

namespace NimaHelper
{
    public static class Privacy
    {
        public static string SafeError(Exception error)
        {
            string message = error.GetType().Name + ": " + error.Message;
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile)) message = Regex.Replace(message, Regex.Escape(profile), "%USERPROFILE%", RegexOptions.IgnoreCase);
            message = Regex.Replace(message, @"(?i)[a-z]:[\\/][^\r\n\""'<>]*", "<local-path>");
            message = Regex.Replace(message, @"\\\\[^\s\""'<>]+", "<network-path>");
            return message;
        }
    }
}
