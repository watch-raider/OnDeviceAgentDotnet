using DriverAgent.Maui.Models;

namespace DriverAgent.Maui.Views;

public sealed class ChatTemplateSelector : DataTemplateSelector
{
	public DataTemplate? UserTemplate { get; set; }
	public DataTemplate? AssistantTemplate { get; set; }
	public DataTemplate? StatusTemplate { get; set; }
	public DataTemplate? ErrorTemplate { get; set; }

	protected override DataTemplate OnSelectTemplate(object item, BindableObject container) =>
		(item is ChatMessageVm message ? message.Kind : MessageKind.Assistant) switch
		{
			MessageKind.User => UserTemplate!,
			MessageKind.Status => StatusTemplate!,
			MessageKind.Error => ErrorTemplate!,
			_ => AssistantTemplate!,
		};
}
