using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;

namespace Minimal.Mvvm.Wpf;

/// <summary>
/// Manages the keyboard shortcuts of the Window the associated element belongs to.
/// </summary>
/// <remarks>
/// <para>
/// The shortcuts are declared in <see cref="InputBindings"/> and are mirrored to the <see cref="UIElement.InputBindings"/>
/// of the Window: applied when the Window is resolved, kept in sync while the collection changes, and removed when the
/// Window goes away or the service is detached.
/// </para>
/// <para>
/// There should be one instance per Window. WPF does not merge duplicate bindings: the first matching binding wins,
/// so a gesture declared by two services silently disables the second one.
/// </para>
/// <para>
/// Local bindings of the focused element keep priority, because WPF looks through the input bindings of the element
/// and then walks up the tree.
/// </para>
/// </remarks>
public class WindowInputBindingsService : WindowServiceBase
{
    #region Dependency Properties

    private static readonly DependencyPropertyKey InputBindingsPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(InputBindings), typeof(ObservableCollection<InputBinding>), typeof(WindowInputBindingsService),
        new PropertyMetadata(defaultValue: null));

    /// <summary>
    /// Identifies the <see cref="InputBindings"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty InputBindingsProperty = InputBindingsPropertyKey.DependencyProperty;

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowInputBindingsService"/> class.
    /// </summary>
    public WindowInputBindingsService()
    {
        var inputBindings = new ObservableCollection<InputBinding>();
        inputBindings.CollectionChanged += OnInputBindingsChanged;
        SetValue(InputBindingsPropertyKey, inputBindings);
    }

    #region Properties

    /// <summary>
    /// Gets the shortcuts applied to the Window.
    /// </summary>
    public ObservableCollection<InputBinding> InputBindings => (ObservableCollection<InputBinding>)GetValue(InputBindingsProperty);

    #endregion

    #region Event Handlers

    private void OnInputBindingsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Window is not { } window)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            SyncInputBindings(window);
            return;
        }

        if (e.OldItems is { Count: > 0 })
        {
            foreach (InputBinding inputBinding in e.OldItems)
            {
                window.InputBindings.Remove(inputBinding);
            }
        }
        if (e.NewItems is { Count: > 0 })
        {
            foreach (InputBinding inputBinding in e.NewItems)
            {
                AddInputBinding(window, inputBinding);
            }
        }
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    protected override void OnWindowChanged(Window? oldWindow, Window? newWindow)
    {
        if (oldWindow != null)
        {
            foreach (var inputBinding in InputBindings)
            {
                oldWindow.InputBindings.Remove(inputBinding);
            }
        }
        if (newWindow != null)
        {
            SyncInputBindings(newWindow);
        }

        base.OnWindowChanged(oldWindow, newWindow);
    }

    private void SyncInputBindings(Window window)
    {
        foreach (var inputBinding in InputBindings)
        {
            AddInputBinding(window, inputBinding);
        }
    }

    private static void AddInputBinding(Window window, InputBinding inputBinding)
    {
        // The same instance cannot be owned by two collections: the collection provides the inheritance context
        // for the binding, so adding it twice would move the DataContext instead of duplicating the shortcut.
        if (!window.InputBindings.Contains(inputBinding))
        {
            window.InputBindings.Add(inputBinding);
        }
    }

    #endregion
}