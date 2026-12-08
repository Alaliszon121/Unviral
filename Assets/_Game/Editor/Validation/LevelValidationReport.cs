using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace InvestigationGame.Editor
{
    public enum ValidationSeverity { Warning, Error }

    public sealed class LevelValidationIssue
    {
        public ValidationSeverity Severity { get; }
        public string Code { get; }
        public string Location { get; }
        public string Message { get; }

        public LevelValidationIssue(ValidationSeverity severity, string code, string location, string message)
        {
            Severity = severity;
            Code = code;
            Location = location;
            Message = message;
        }

        public override string ToString() => $"[{Code}] {Location}: {Message}";
    }

    /// <summary>Strings rather than scene object references: preview scenes are closed after validation.</summary>
    public sealed class LevelValidationReport
    {
        private readonly List<LevelValidationIssue> _issues = new();
        public IReadOnlyList<LevelValidationIssue> Issues => _issues;
        public int ErrorCount => _issues.Count(issue => issue.Severity == ValidationSeverity.Error);
        public int WarningCount => _issues.Count(issue => issue.Severity == ValidationSeverity.Warning);

        public void Error(string code, string location, string message) =>
            _issues.Add(new LevelValidationIssue(ValidationSeverity.Error, code, location, message));
        public void Warning(string code, string location, string message) =>
            _issues.Add(new LevelValidationIssue(ValidationSeverity.Warning, code, location, message));

        public void Log()
        {
            foreach (var issue in _issues)
                if (issue.Severity == ValidationSeverity.Error) Debug.LogError(issue.ToString());
                else Debug.LogWarning(issue.ToString());
            Debug.Log($"Unviral validation: {ErrorCount} error(s), {WarningCount} warning(s). " +
                (ErrorCount == 0 ? "No blocking configuration issues found." : "Correct the reported errors before building."));
        }
    }
}
