using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Data;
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

    /// <summary>
    /// Gets the bindings actually added to the window: clones of <see cref="InputBindings"/>.
    /// </summary>
    private List<InputBinding> PublishedBindings { get; } = [];

    /// <summary>
    /// Gets the bindings taken away from the templates and applied to the published clones.
    /// </summary>
    private Dictionary<(InputBinding Template, DependencyProperty Property), BindingBase?> TemplateBindings { get; } = [];

    #endregion

    #region Event Handlers

    private void OnInputBindingsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        DetachTemplateBindings();

        // The window holds clones, so any change of the templates is applied by republishing them.
        if (!IsPublished || Window is not { } window)
        {
            return;
        }

        Unpublish(window);
        Publish(window);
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
        Publish(window);
    }

    private void OnAssociatedObjectUnloaded(object sender, RoutedEventArgs e)
    {
        if (!IsPublished)
        {
            return;
        }

        IsPublished = false;
        Unpublish(Window);
    }

    #endregion

    #region Methods

    /// <inheritdoc />
    protected override void OnAttached()
    {
        base.OnAttached();

        DetachTemplateBindings();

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
        Unpublish(Window);

        base.OnDetaching();
    }

    /// <inheritdoc />
    protected override void OnWindowChanged(Window? oldWindow, Window? newWindow)
    {
        Unpublish(oldWindow);
        if (IsPublished)
        {
            Publish(newWindow);
        }

        base.OnWindowChanged(oldWindow, newWindow);
    }

    private void Publish(Window? window)
    {
        if (window == null)
        {
            return;
        }

        foreach (var inputBinding in InputBindings)
        {
            var published = CreatePublishedBinding(inputBinding);

            // The clone is added to the window first: only the window's collection gives the binding an inheritance
            // context, and an expression attached without a source reports a data error before the context appears.
            window.InputBindings.Add(published);

            // The command goes last: setting it raises CommandChanged, and a listener may read the rest.
            CopyGestureBindings(inputBinding, published);
            CopyBinding(inputBinding, published, InputBinding.CommandParameterProperty);
            CopyBinding(inputBinding, published, InputBinding.CommandTargetProperty);
            CopyBinding(inputBinding, published, InputBinding.CommandProperty);
            PublishedBindings.Add(published);
        }
    }

    private void Unpublish(Window? window)
    {
        foreach (var published in PublishedBindings)
        {
            // The expressions are detached while the window still provides the inheritance context: a binding that
            // loses its source and gets re-evaluated reports a data error ("Cannot find governing FrameworkElement").
            // The command goes first: clearing it raises CommandChanged, and a listener may still read the rest.
            BindingOperations.ClearBinding(published, InputBinding.CommandProperty);
            BindingOperations.ClearBinding(published, InputBinding.CommandTargetProperty);
            BindingOperations.ClearBinding(published, InputBinding.CommandParameterProperty);
            ClearGestureBindings(published);
            window?.InputBindings.Remove(published);
        }

        PublishedBindings.Clear();
    }

    /// <summary>
    /// Creates the binding that is actually added to the window.
    /// </summary>
    private static InputBinding CreatePublishedBinding(InputBinding template)
    {
        return template switch
        {
            // KeyGesture is immutable and KeyBinding never subscribes to it, so the instance can be shared:
            // the clone gets the same gesture, including a custom DisplayString.
            KeyBinding keyBinding => new KeyBinding { Gesture = keyBinding.Gesture },
            // MouseGesture is mutable and MouseBinding subscribes to its PropertyChanged without ever unsubscribing,
            // so a shared gesture would keep every published clone alive. The clone gets its own instance instead;
            // Modifiers have to be carried over because MouseBinding synchronizes only MouseAction.
            MouseBinding mouseBinding => mouseBinding.Gesture is MouseGesture mouseGesture
                ? new MouseBinding { Gesture = new MouseGesture(mouseGesture.MouseAction, mouseGesture.Modifiers) }
                : new MouseBinding { MouseAction = mouseBinding.MouseAction },
            _ => throw new NotSupportedException($"The input binding {template.GetType().Name} is not supported.")
        };
    }

    /// <summary>
    /// Takes the bindings away from the templates and keeps them for the published clones.
    /// </summary>
    /// <remarks>
    /// A binding on an <see cref="InputBinding"/> resolves its source through the inheritance context of the collection
    /// the binding belongs to. The templates live in a plain collection an element never owns, so the source cannot be
    /// found and the expression reports a data error as soon as it activates. Holding the templates free of bindings
    /// keeps them dormant; the clones get the very same <see cref="BindingBase"/>, so converters, formats and sources
    /// keep working.
    /// </remarks>
    private void DetachTemplateBindings()
    {
        foreach (var template in InputBindings)
        {
            DetachTemplateBinding(template, InputBinding.CommandProperty);
            DetachTemplateBinding(template, InputBinding.CommandTargetProperty);
            DetachTemplateBinding(template, InputBinding.CommandParameterProperty);
            DetachGestureBindings(template);
        }
    }

    private void DetachTemplateBinding(InputBinding template, DependencyProperty property)
    {
        var key = (template, property);
        if (TemplateBindings.ContainsKey(key))
        {
            return;
        }

        TemplateBindings[key] = BindingOperations.GetBindingBase(template, property);
        BindingOperations.ClearBinding(template, property);
    }

    private void CopyBinding(InputBinding template, InputBinding published, DependencyProperty property)
    {
        // Reading a bound property would activate the expression on the template, so the binding is taken from the
        // snapshot and the local value is read only when the template has no binding at all.
        if (TemplateBindings.TryGetValue((template, property), out var binding) && binding != null)
        {
            BindingOperations.SetBinding(published, property, binding);
        }
        else
        {
            published.SetValue(property, template.GetValue(property));
        }
    }

    /// <summary>
    /// Detaches the bindings of the gesture properties of a template.
    /// </summary>
    /// <remarks>
    /// The gesture itself is a plain property backed by an internal dependency property, so it cannot be bound;
    /// <see cref="KeyBinding"/> and <see cref="MouseBinding"/> expose the gesture parts as public dependency
    /// properties, and those can be bound.
    /// </remarks>
    private void DetachGestureBindings(InputBinding template)
    {
        switch (template)
        {
            case KeyBinding:
                DetachTemplateBinding(template, KeyBinding.KeyProperty);
                DetachTemplateBinding(template, KeyBinding.ModifiersProperty);
                break;
            case MouseBinding:
                DetachTemplateBinding(template, MouseBinding.MouseActionProperty);
                break;
        }
    }

    private void CopyGestureBindings(InputBinding template, InputBinding published)
    {
        switch (published)
        {
            case KeyBinding:
                CopyGestureBinding(template, published, KeyBinding.KeyProperty);
                CopyGestureBinding(template, published, KeyBinding.ModifiersProperty);
                break;
            case MouseBinding:
                CopyGestureBinding(template, published, MouseBinding.MouseActionProperty);
                break;
        }
    }

    private void CopyGestureBinding(InputBinding template, InputBinding published, DependencyProperty property)
    {
        // Only a binding is copied: the gesture value is already built by CreatePublishedBinding, and copying the
        // template's MouseGesture instance would make the clone subscribe to a gesture owned by the template.
        if (TemplateBindings.TryGetValue((template, property), out var binding) && binding != null)
        {
            BindingOperations.SetBinding(published, property, binding);
        }
    }

    private static void ClearGestureBindings(InputBinding published)
    {
        switch (published)
        {
            case KeyBinding:
                BindingOperations.ClearBinding(published, KeyBinding.KeyProperty);
                BindingOperations.ClearBinding(published, KeyBinding.ModifiersProperty);
                break;
            case MouseBinding:
                BindingOperations.ClearBinding(published, MouseBinding.MouseActionProperty);
                break;
        }
    }

    #endregion
}
