using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;

namespace WMS.UI.Controllers
{

    [ValidateAntiForgeryToken]
    public class AdminController : Controller
    {
        // 1. 生成缓存键
        // [修改点1] 去掉了 Request.UserHostAddress，只对 username 限制，避免 IP 变动导致失效
        private string FailKey(string username) =>
            $"LoginFail:{username}";
        // 2. 获取当前失败次数
        private int GetFailCount(string username) =>
            (int)(HttpRuntime.Cache[FailKey(username)] ?? 0);
        // 3. 记录一次失败（滑动 15 分钟）
        private void RecordFail(string username)
        {
            int count = GetFailCount(username) + 1;
            string key = FailKey(username);
            if (count >= 6)   // 永久锁定
            {
                // 永不过期（null = 永久）
                HttpRuntime.Cache.Insert(key, count, null,
                                          DateTime.MaxValue, TimeSpan.Zero);
                // 可选：写数据库/发邮件通知管理员
                // NotifyAdminPermanentLock(username);
                //int id = Convert.ToInt32(Request["Id"]);
                WCF.AdminService.WhUser whUser = new WCF.AdminService.WhUser();
                whUser.Status = "UnActive";
                whUser.UserName = username;
                whUser.UpdateUser = "SYSLoginLock";
                whUser.UpdateDate = DateTime.Now;
                int result = cf.WhUserEdit(whUser, new string[] { "Status", "UpdateUser", "UpdateDate" });
            }
            else  // 1-5 次：滑动 15 分钟
            {
                HttpRuntime.Cache.Insert(key, count, null,
                                          DateTime.Now.AddMinutes(15), TimeSpan.Zero);
            }
        }
        // 4. 成功登录后清零
        private void ClearFail(string username) =>
            HttpRuntime.Cache.Remove(FailKey(username));
        WCF.AdminService.AdminServiceClient cf = new WCF.AdminService.AdminServiceClient();
        Helper Helper = new Helper();
        [DefaultRequestAttribute]
        [NoCheck]
        public ActionResult Index()
        {
            return View();
        }
        [NoCheck]
        public ActionResult NoPermission()
        {
            return View();
        }
        [NoCheck]
        [ValidateAntiForgeryToken]
        [HttpPost]
        public ActionResult LoginCheck(WCF.AdminService.WhUser whUser, string WhCode)
        {
            //string url = "http://localhost:52375/api/test?ReceiptId=123";
            //string JSONData = "{Id:123,ReceiptId:'EI123',ItemNumber:'ITEM123',RecModeldetail:[{title:'这是一个标题',body:'what'},{title:'这是一个标题1',body:'what1'}]}";
            ////string JSONData = "{ReceiptId:'EI23121'}";
            //HttpWebRequest request = (HttpWebRequest)HttpWebRequest.Create(url);
            //request.Method = "Post";
            //request.ContentType = "application/json";
            //SetWebRequest(request);
            //byte[] data = Encoding.UTF8.GetBytes(JSONData);
            //WriteRequestData(request, data);
            //return ReadResponse(request.GetResponse());
            int fail = GetFailCount(whUser.UserName);
            if (fail >= 6)
                return Helper.RedirectAjax("err", "账户已永久锁定，请联系管理员解锁！", null, "");
            //  Json(new { ok = false, msg = "账户已永久锁定，请联系管理员解锁" });
            if (fail >= 3)
            {
                // [修改点2] 必须调用 RecordFail 来刷新 15 分钟计时器。
                // 否则一旦达到3次，即使过了15分钟，只要再错一次，旧的时间没更新，逻辑会混乱。
                RecordFail(whUser.UserName);
                return Helper.RedirectAjax("err", "账户已锁定15分钟，请稍后再试!", null, "");
            }
            bool result = Helper.LoginUser(whUser, 0, WhCode);
            if (result)
            {
                //清除缓存 (您原本的代码就有，保持不变)
                ClearFail(whUser.UserName);
                string aaa = Session["whCompany"].ToString();
                var sqlWhUser = cf.LoginIn(whUser);
                var sql = from r in cf.WhInfoList(Convert.ToInt32(Session["whCompany"].ToString()), Session["userName"].ToString())
                          select new Model.EipSelectItems()
                          {
                              key = r.WhName,     //text
                              val = r.WhCode
                          };
                if (!string.IsNullOrEmpty(WhCode))
                {
                    sql = sql.Where(u => u.val == WhCode);
                }
                int counts = sql.Count();
                if (counts > 1)
                {
                    //多个的时候不跳转等设置好以后再跳转
                    return Helper.RedirectAjax("ok", null, sql.ToList(), null);
                }
                else
                {
                    //1个的时候直接设置whCode
                    Helper.setWhCode(sql.ToList()[0].val, 1);
                    DateTime? updateDate = sqlWhUser.UpdateDate;
                    //CheckFlag:0关闭密码检测，1开启密码检测
                    if ((sqlWhUser.CheckFlag ?? 0) == 0)
                    {
                        return Helper.RedirectAjax("ok", null, null, "/Admin/Common/Index");
                    }
                    else
                    {
                        if (updateDate == null || updateDate <= DateTime.Now.AddDays(-30))
                            return Helper.RedirectAjax("ok", null, null, "/Admin/Common/Index?ifPWUnActive=Y");
                        else
                            return Helper.RedirectAjax("ok", null, null, "/Admin/Common/Index");
                    }
                }
            }
            else
            {
                // 密码错误记录 (您原本的代码就有，保持不变)
                RecordFail(whUser.UserName);
                return Helper.RedirectAjax("err", "用户名或密码错误！", null, "");
            }
        }
        [ValidateAntiForgeryToken]
        public ActionResult UserUpdatePwd()
        {
            WCF.AdminService.WhUser whUser = new WCF.AdminService.WhUser();
            whUser.UserName = Session["userName"].ToString();
            whUser.PassWord = Request["txt_pwd"];

            MD5 md5Hasher = MD5.Create();
            byte[] data = md5Hasher.ComputeHash(Encoding.GetEncoding("UTF-8").GetBytes(whUser.PassWord));
            whUser.PassWord = BitConverter.ToString(data);

            WCF.AdminService.WhUser result = cf.LoginIn(whUser);

            if (result != null)
            {
                WCF.AdminService.WhUser whUserUpdate = new WCF.AdminService.WhUser();
                whUserUpdate.Id = Convert.ToInt32(Session["userId"]);
                whUserUpdate.PassWord = Request["txt_new_pwd"];

                int count = cf.UserUpdatePwd(whUserUpdate);
                if (count > 0)
                {
                    return Helper.RedirectAjax("ok", "密码修改成功！", null, "");
                }
                else
                {
                    return Helper.RedirectAjax("err", "对不起，密码修改失败！", null, "");
                }
            }
            else
            {
                return Helper.RedirectAjax("err", "对不起，旧密码错误，修改失败！", null, "");
            }
        }
        [NoCheck]
        public ActionResult ExitSys()
        {
            Session["userId"] = null;
            Session["userName"] = null;
            Session["whCode"] = null;
            Session["userNameCN"] = null;
            Session["userPermission"] = null;
            Session["userMenu"] = null;
            Session["passWord"] = null;
            return Helper.RedirectAjax("ok", "", null, "/Admin/Admin/Index");
        }

    }
}
