using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http.Controllers;
using System.Web.Http.Filters;

public class ApiKeyAuthenticationAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(HttpActionContext actionContext)
    {
        var headers = actionContext.Request.Headers;

        // 检查 API Key
        if (!headers.Contains("X-API-Key"))
        {
            actionContext.Response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("Missing API Key")
            };
            return;
        }

        var apiKey = headers.GetValues("X-API-Key").FirstOrDefault();

        // 验证 API Key
        if (!IsValidApiKey(apiKey))
        {
            actionContext.Response = new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("Invalid API Key")
            };
            return;
        }

        base.OnActionExecuting(actionContext);
    }

    private bool IsValidApiKey(string apiKey)
    {
     
        return apiKey == "your-secret-api-key";
    }
}