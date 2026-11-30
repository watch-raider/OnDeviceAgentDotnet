using CommunityToolkit.Mvvm.ComponentModel;

namespace DriverAgent.Maui.Models;

public enum MessageKind
{
    User,
    Assistant,
    /// <summary>A tool the assistant is running, e.g. "Checking your daily summary…".</summary>
    Status,
    Error,
}

public partial class ChatMessageVm(MessageKind kind, string text = "") : ObservableObject
{
    public MessageKind Kind { get; } = kind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayText))]
    private string _text = text;

    /// <summary>The model answers in Markdown, which a Label doesn't render, so strip the common markers.</summary>
    public string DisplayText => Kind == MessageKind.Assistant ? MarkdownLite.ToPlainText(Text) : Text;
}

internal static class MarkdownLite
{
    public static string ToPlainText(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n').Select(line =>
        {
            var trimmed = line.TrimStart();
            var indent = line[..(line.Length - trimmed.Length)];
            if (trimmed.StartsWith("- ") || trimmed.StartsWith("* "))
                trimmed = "• " + trimmed[2..];
            trimmed = trimmed.TrimStart('#').TrimStart();
            return indent + trimmed;
        });

        return string.Join('\n', lines)
            .Replace("**", "")
            .Replace("__", "")
            .Replace("```", "")
            .Replace("`", "");
    }
}
