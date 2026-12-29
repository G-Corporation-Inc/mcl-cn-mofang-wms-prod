using System;
using System.Reflection;
using System.Text;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using System.Web.Security;

namespace WMS.UI
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            MvcHandler.DisableMvcResponseHeader = true;
            AreaRegistration.RegisterAllAreas();
            FilterConfig.RegisterGlobalFilters(GlobalFilters.Filters);
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            // ModelBinders.Binders.DefaultBinder = new Controllers.InputValidationModelBinder();

            //注册全局的自定义MVC异常过滤器
            GlobalFilters.Filters.Add(new MVCExceptionFilterAttribution());
        }
        //}
        //protected void Application_EndRequest(object sender, EventArgs e)
        //{
        //    var headers = Response.Headers;
        //    for (int i = 0; i < headers.Count; i++)
        //    {
        //        string key = headers.GetKey(i);
        //        if (!key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)) continue;

        //        string raw = headers.Get(i);
        //        if (!raw.Contains("ASP.NET_SessionId") && !raw.Contains(".ASPXAUTH")) continue;

        //        // 1. 先确保 SameSite=Strict
        //        if (!raw.Contains("SameSite=Strict"))
        //            raw = raw.Replace("SameSite=Lax", "SameSite=Strict")
        //                     .Replace("HttpOnly", "HttpOnly; SameSite=Strict");

        //        // 2. 确保 Secure（HTTPS 才加）
        //        if (!raw.Contains("; Secure") && Request.IsSecureConnection)
        //            raw += "; Secure";

        //        // 3. 原地替换
        //        headers.Remove("Set-Cookie");
        //        headers.Add("Set-Cookie", raw);
        //        break;
        //    }
        //}


        //protected void Application_EndRequest(object sender, EventArgs e)
        //{
        //    // 1. 检查响应中是否有 Set-Cookie 头
        //    if (Response.Headers.AllKeys.Contains("Set-Cookie"))
        //    {
        //        // 2. 获取所有 Set-Cookie 的值
        //        var cookieHeaders = Response.Headers.GetValues("Set-Cookie");
        //        // 3. 准备一个新的列表来存放修改后的 Cookie
        //        var newCookies = new List<string>();
        //        if (cookieHeaders != null)
        //        {
        //            foreach (var raw in cookieHeaders)
        //            {
        //                string newRaw = raw;
        //                // 只处理 ASP.NET_SessionId 和 .ASPXAUTH
        //                if (newRaw.Contains("ASP.NET_SessionId") || newRaw.Contains(".ASPXAUTH"))
        //                {
        //                    // 1. 确保 SameSite=Strict
        //                    if (!newRaw.Contains("SameSite"))
        //                    {
        //                        newRaw += "; SameSite=Strict";
        //                    }
        //                    else if (newRaw.Contains("SameSite=Lax"))
        //                    {
        //                        newRaw = newRaw.Replace("SameSite=Lax", "SameSite=Strict");
        //                    }
        //                    // 2. 确保 Secure（仅在 HTTPS 下）
        //                    if (!newRaw.Contains("; Secure") && Request.IsSecureConnection)
        //                    {
        //                        newRaw += "; Secure";
        //                    }
        //                }
        //                newCookies.Add(newRaw);
        //            }
        //            // 4. 移除旧的，添加新的
        //            Response.Headers.Remove("Set-Cookie");
        //            foreach (var c in newCookies)
        //            {
        //                Response.Headers.Add("Set-Cookie", c);
        //            }
        //        }
        //    }
    }

}
