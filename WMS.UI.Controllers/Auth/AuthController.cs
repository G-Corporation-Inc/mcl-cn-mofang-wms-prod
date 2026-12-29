using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;
using System.Xml;

namespace WMS.UI.Controllers
{

    [NoCheck]

    public class AuthController : Controller
    {
        WCF.AdminService.AdminServiceClient cf = new WCF.AdminService.AdminServiceClient();
        Helper Helper = new Helper();

        [DefaultRequestAttribute]
        public ActionResult Index()
        {
            return View();
        }
        public ActionResult Login()
        {
            string key = "SAMLResponse";
            if (Request.Form.GetValues(key) != null)
            {
                string sourceSamlResponseXml = Request.Form.GetValues(key)[0];
                string samlResponseXml = Encoding.UTF8.GetString(Convert.FromBase64String(sourceSamlResponseXml));
          
                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.LoadXml(samlResponseXml);
                //命名空间
                XmlNamespaceManager xmlNamespaceManager = new XmlNamespaceManager(xmlDoc.NameTable);
                xmlNamespaceManager.AddNamespace("samlp", "urn:oasis:names:tc:SAML:2.0:protocol");
                xmlNamespaceManager.AddNamespace("assertion", "urn:oasis:names:tc:SAML:2.0:assertion");
                //只读取数据，不验证数据的完整性（不验签）
                string loginNo = xmlDoc.SelectSingleNode("/samlp:Response/assertion:Assertion/assertion:Subject/assertion:NameID", xmlNamespaceManager).InnerXml;

                //Response.Write(loginNo);
                //return new EmptyResult();
                if (!string.IsNullOrEmpty(loginNo))
                {
                    WCF.AdminService.WhUser whUser = new WCF.AdminService.WhUser();
                    // 将获取到的 mail 赋值给 UserName，用于匹配 WMS 系统中的用户名
                    whUser.UserCode = loginNo;
                    whUser.PassWord = "";

                    return LoginCheck(whUser, null);
                }
                else
                {
                    Response.Write("无法从SAML响应中获取用户邮箱！");
                    return new EmptyResult();
                }
            }
            else
            {
                Response.Write("非法访问，不能直接浏览本页面！");
            }
            return new EmptyResult();
        }
        [ValidateAntiForgeryToken]
        public ActionResult InitiateSSO()
        {
            // 1. 从配置文件获取 SAML 参数
            string spEntityId = ConfigurationManager.AppSettings["SAML.EntityId"];
            string assertionConsumerServiceUrl = ConfigurationManager.AppSettings["SAML.AssertionConsumerServiceUrl"];
            string idpLoginUrl = ConfigurationManager.AppSettings["SAML.IdPLoginUrl"];
            // 2. 生成 SAML AuthnRequest XML
            string samlRequest = BuildSAMLAuthnRequest(spEntityId, assertionConsumerServiceUrl);
            // 3. 编码 SAML Request (保持之前的 EncodeSAMLRequest 方法不变)
            string encodedRequest = EncodeSAMLRequest(samlRequest);
            // 4. 【关键】进行 UrlEncode
            // 修正点：确保这一行被执行
            string finalParam = System.Web.HttpUtility.UrlEncode(encodedRequest);
            // 5. 构建重定向 URL
            // 修正点：确保变量名是 redirectUrl，并且 finalParam 已经被赋值
            string redirectUrl = string.Format("{0}?SAMLRequest={1}", idpLoginUrl, finalParam);
            // 6. 执行跳转
            // 修正点：确保变量名是 redirectUrl，拼写正确！
            return Redirect(redirectUrl);
        }
        /// <summary>
        /// 构建标准的 SAML 2.0 AuthnRequest XML 字符串
        /// </summary>
        private string BuildSAMLAuthnRequest(string spEntityId, string acsUrl)
        {
            // ID 必须以 "id" 开头
            string id = "id" + Guid.NewGuid().ToString();
            DateTime issueInstant = DateTime.UtcNow;
            using (StringWriter sw = new StringWriter())
            {
                XmlWriterSettings settings = new XmlWriterSettings
                {
                    Encoding = Encoding.UTF8,
                    OmitXmlDeclaration = true, // 必须省略声明
                    Indent = false
                };
                using (XmlWriter writer = XmlWriter.Create(sw, settings))
                {
                    // 1. 根元素
                    writer.WriteStartElement("samlp", "AuthnRequest", "urn:oasis:names:tc:SAML:2.0:protocol");
                    writer.WriteAttributeString("xmlns", "saml", null, "urn:oasis:names:tc:SAML:2.0:assertion");
                    // 【删除】下面这行多余的 metadata 命名空间！
                    // writer.WriteAttributeString("xmlns", null, null, "urn:oasis:names:tc:SAML:2.0:metadata");
                    writer.WriteAttributeString("ID", id);
                    writer.WriteAttributeString("Version", "2.0");
                    writer.WriteAttributeString("IssueInstant", issueInstant.ToString("o", CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("AssertionConsumerServiceURL", acsUrl);
                    writer.WriteAttributeString("ProtocolBinding", "urn:oasis:names:tc:SAML:2.0:bindings:HTTP-POST");
                    // 确保这里的 Destination 是你的配置里的值，或者硬编码也可以
                    writer.WriteAttributeString("Destination", "https://login.microsoftonline.com/05d75c05-fa1a-42e7-9cf1-eb416c396f2d/saml2");
                    // 2. Issuer
                    writer.WriteStartElement("saml", "Issuer", null);
                    writer.WriteString(spEntityId);
                    writer.WriteEndElement(); // Issuer
                                              // 3. NameIDPolicy
                    writer.WriteStartElement("samlp", "NameIDPolicy", null);
                    writer.WriteAttributeString("Format", "urn:oasis:names:tc:SAML:1.1:nameid-format:unspecified");
                    writer.WriteAttributeString("AllowCreate", "true");
                    writer.WriteEndElement(); // NameIDPolicy
                    writer.WriteEndElement(); // AuthnRequest
                }
                string generatedXml = sw.ToString();
                System.Diagnostics.Debug.WriteLine("[DEBUG] 生成的SAML Request XML:");
                System.Diagnostics.Debug.WriteLine(generatedXml);
                return generatedXml;
            }
        }
        private string EncodeSAMLRequest(string samlRequest)
        {
            // 1. 将XML字符串转换为UTF-8字节数组
            byte[] stringBytes = Encoding.UTF8.GetBytes(samlRequest);

            // 2. 使用MemoryStream接收压缩后的数据
            using (MemoryStream compressedStream = new MemoryStream())
            {
    

                // 4. 获取原始DEFLATE压缩数据（不含任何头信息）
                byte[] compressedBytes = compressedStream.ToArray();

                // 5. 进行标准Base64编码
                string base64Encoded = Convert.ToBase64String(compressedBytes);

                // 6. 进行URL安全编码（SAML规范要求）
                // 注意：这一步必须严格按照RFC 4648 'base64url'标准
                return HttpUtility.UrlEncode(base64Encoded)
                                .Replace("%", "")
                                .Replace("+", "-")
                                .Replace("/", "_")
                                .Replace("=", "");
            }
        }
        [ValidateAntiForgeryToken]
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


            bool result = Helper.LoginUser(whUser, 0, WhCode);

            if (result)
            {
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
                     //Response.Write(sqlWhUser.UserCode+sqlWhUser.UserName);
                    if (sqlWhUser.UserCode != sqlWhUser.UserName)
                    {
                        Helper.setWhCode(sql.ToList()[0].val, 1);
                        return View("~/Areas/Admin/Views/Admin/LoginSuccessRedirect.cshtml");
                    }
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
        [ValidateAntiForgeryToken]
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
