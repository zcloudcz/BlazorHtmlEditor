using BlazorHtmlEditor.Internal;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace BlazorHtmlEditor.Tests;

public abstract class EditorContext : BunitContext
{
    protected EditorContext()
    {
        JSInterop.Mode = JSRuntimeMode.Strict;
        Module = JSInterop.SetupModule(EditorModule.Path);
        Module.SetupVoid("setPreview", _ => true).SetVoidResult();
        Module.SetupVoid("disposeInstance", _ => true).SetVoidResult();
        Handle = Module.SetupModule("create", _ => true);
        Handle.SetupVoid(_ => true).SetVoidResult();
        Handle.Setup<bool>("insert", _ => true).SetResult(true);
        Handle.Setup<bool>("format", _ => true).SetResult(true);
        Flush = Handle.Setup<FlushResult>("flush", _ => true);
        Flush.SetResult(new FlushResult { Changed = false });
    }

    protected BunitJSInterop Module { get; }

    protected BunitJSInterop Handle { get; }

    private protected JSRuntimeInvocationHandler<FlushResult> Flush { get; }

    protected IReadOnlyList<JSRuntimeInvocation> HandleCalls(string identifier) =>
        Handle.Invocations[identifier].ToList();

    protected IReadOnlyList<JSRuntimeInvocation> ModuleCalls(string identifier) =>
        Module.Invocations[identifier].ToList();

    private protected static EditorCreateOptions CreateOptions(JSRuntimeInvocation create) => (EditorCreateOptions)create.Arguments[5]!;

    protected sealed class Parent
    {
        public string Value { get; set; } = string.Empty;

        public List<string> Changes { get; } = new();
    }

    protected IRenderedComponent<HtmlCodeEditor> RenderBound(Parent parent, Action<ComponentParameterCollectionBuilder<HtmlCodeEditor>>? extra = null)
    {
        return Render<HtmlCodeEditor>(p =>
        {
            p.Add(x => x.Value, parent.Value);
            p.Add(x => x.ValueChanged, EventCallback.Factory.Create<string>(this, v =>
            {
                parent.Value = v;
                parent.Changes.Add(v);
            }));
            extra?.Invoke(p);
        });
    }

    protected static void SetValueParam(IRenderedComponent<HtmlCodeEditor> cut, string value) =>
        cut.Render(p => p.Add(x => x.Value, value));

    protected void AddServices(Action<IServiceCollection> configure) => configure(Services);
}
