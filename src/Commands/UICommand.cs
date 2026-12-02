using System.Windows.Input;

namespace Minimal.Mvvm.Wpf;

/// <summary>
/// Represents a UI command with associated properties for use in various scenarios,
/// such as binding to buttons in a WPF application.
/// </summary>
public partial class UICommand : BindableBase
{
    #region Properties

    /// <summary>
    /// Gets or sets a value indicating whether the command is a cancel action.
    /// </summary>
    [Notify]
    private bool _isCancel;

    /// <summary>
    /// Gets or sets the command to be executed.
    /// </summary>
    [Notify]
    private ICommand? _command;

    /// <summary>
    /// Gets or sets the parameter passed to the command.
    /// </summary>
    [Notify]
    private object? _commandParameter;

    /// <summary>
    /// Gets or sets the content displayed on the UI element, such as the text of a button.
    /// </summary>
    [Notify] 
    private object? _content;

    /// <summary>
    /// Gets or sets the identifier for the command.
    /// </summary>
    [Notify] 
    private object? _id;

    /// <summary>
    /// Gets or sets a value indicating whether the command is a default action.
    /// </summary>
    [Notify]
    private bool _isDefault;

    /// <summary>
    /// Gets or sets a value indicating whether the command is available to the user.
    /// </summary>
    /// <remarks>
    /// A button combines this value with the <see cref="ICommand.CanExecute"/> of its <see cref="Command"/>: the
    /// bound value can only disable the button further, it never enables it against the command.
    /// </remarks>
    [Notify]
    private bool _isEnabled = true;

    /// <summary>
    /// Gets or sets the tag property.
    /// </summary>
    [Notify] 
    private object? _tag;

    #endregion
}
