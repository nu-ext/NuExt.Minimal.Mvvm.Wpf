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
/// of the Window: applied when the element is loaded into the Window, kept in sync while the collection changes, and
/// removed when the element is unloaded, the Window goes away or the service is detached.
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

    /// <summary>
    /// Gets a value indicating whether the bindings are published to the Window, i.e. set between the Loaded and
    /// the Unloaded events of the associated element.
    /// </summary>
    /// <remarks>
    /// This is what keeps an unloaded view from leaking: a view created by a template is discarded together with
    /// its behaviors collection, so nothing calls <see cref="OnDetaching"/> and only Unloaded can take the bindings
    /// out of the Window.
    /// </remarks>
    private bool IsPublished { get; set; }

    #endregion

    #region Event Handlers

    private void OnInputBindingsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!IsPublished || Window is not { } window)
        {
            return;
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            AddInputBindings(window);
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

    private void OnAssociatedObjectLoaded(object sender, RoutedEventArgs e)
    {
        // Loaded/Unloaded arrive as a batch and can come in any order, so the pair is tracked locally:
        // an Unloaded without a preceding Loaded is a spurious notification and must not unpublish anything.
        if (IsPublished || Window is not { } window)
        {
            return;
        }

        IsPublished = true;
        AddInputBindings(window);
    }

    private void OnAssociatedObjectUnloaded(object sender, RoutedEventArgs e)
    {
        if (!IsPublished)
        {
            return;
        }

        IsPublished = false;
        RemoveInputBindings(Window);
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    protected override void OnAttached()
    {
        base.OnAttached();

        AssociatedObject!.Loaded += OnAssociatedObjectLoaded;
        AssociatedObject.Unloaded += OnAssociatedObjectUnloaded;
    }

    /// <inheritdoc />
    protected override void OnDetaching()
    {
        if (AssociatedObject != null)
        {
            AssociatedObject.Loaded -= OnAssociatedObjectLoaded;
            AssociatedObject.Unloaded -= OnAssociatedObjectUnloaded;
        }

        IsPublished = false;
        RemoveInputBindings(Window);

        base.OnDetaching();
    }

    /// <inheritdoc />
    protected override void OnWindowChanged(Window? oldWindow, Window? newWindow)
    {
        RemoveInputBindings(oldWindow);
        if (IsPublished)
        {
            AddInputBindings(newWindow);
        }

        base.OnWindowChanged(oldWindow, newWindow);
    }

    private void AddInputBindings(Window? window)
    {
        if (window == null)
        {
            return;
        }

        foreach (var inputBinding in InputBindings)
        {
            AddInputBinding(window, inputBinding);
        }
    }

    private void RemoveInputBindings(Window? window)
    {
        if (window == null)
        {
            return;
        }

        foreach (var inputBinding in InputBindings)
        {
            window.InputBindings.Remove(inputBinding);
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
