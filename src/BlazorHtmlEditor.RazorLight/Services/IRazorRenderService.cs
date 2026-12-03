namespace BlazorHtmlEditor.Services;

public interface IRazorRenderService
{
    Task<string> RenderAsync<TModel>(string razorTemplate, TModel model);
}
