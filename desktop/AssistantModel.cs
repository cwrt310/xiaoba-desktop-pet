using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    // A single text turn. There is no tool registration, conversation history
    // or implicit access to notifications, files, memory or clipboard.
    internal sealed class AssistantModel
    {
        internal readonly Uri Address;
        internal readonly string Name,Prompt;
        internal readonly bool Local;
        internal AssistantModel(string address,string name,string prompt)
        {
            address=(address??"").Trim().TrimEnd('/');
            Uri uri;
            if (address.Length>500 || address.Contains("\\") || address.Any(Char.IsControl) ||
                !Uri.TryCreate(address,UriKind.Absolute,out uri) || uri.UserInfo!="" || uri.Query!="" ||
                uri.Fragment!="" || uri.Port<=0 || uri.Host=="")
                throw new ArgumentException("请填写模型服务地址，不要在地址中填写密钥、参数或账号。");
            Local=uri.Host=="localhost" || uri.Host=="127.0.0.1" || uri.Host=="[::1]";
            if (uri.Scheme!="https" && !(uri.Scheme=="http" && Local))
                throw new ArgumentException("外部服务必须使用 HTTPS。本机可用 http://127.0.0.1 加端口。");
            Address=uri.AbsolutePath.EndsWith("/chat/completions",StringComparison.Ordinal) ? uri :
                new Uri(address+"/chat/completions");
            Name=(name??"").Trim();
            Prompt=(prompt??"").Trim();
            if (Name.Length==0 || Name.Length>160 || Name.Any(Char.IsWhiteSpace) || Name.Any(Char.IsControl))
                throw new ArgumentException("请填写服务中实际可用的模型名。");
            if (Prompt.Length<1 || Prompt.Length>3000)
                throw new ArgumentException("请输入 1 到 3000 个字。");
        }

        internal async Task<string> SendAsync(string key,CancellationToken cancel,HttpMessageHandler testHandler=null)
        {
            // Never follow an HTTP redirect with the confirmed text or bearer token.
            using (var http=new HttpClient(testHandler ?? new HttpClientHandler {
                AllowAutoRedirect=false, UseCookies=false, UseDefaultCredentials=false, UseProxy=false
            }))
            using (var req=new HttpRequestMessage(HttpMethod.Post,Address))
            {
                http.Timeout=TimeSpan.FromSeconds(60);
                http.MaxResponseContentBufferSize=262144;
                var serializer=new JavaScriptSerializer { MaxJsonLength=262144,RecursionLimit=24 };
                var body=serializer.Serialize(new { model=Name,stream=false,
                    messages=new[]{new { role="user",content=Prompt }} });
                req.Content=new StringContent(body,Encoding.UTF8,"application/json");
                if (!String.IsNullOrEmpty(key))
                {
                    if (key.Length>1024 || key.Any(c=>c<=32 || c>=127))
                        throw new ArgumentException("密钥格式有误，请重新输入。");
                    req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                }
                cancel.ThrowIfCancellationRequested();
                using (var response=await http.SendAsync(req,HttpCompletionOption.ResponseContentRead,cancel).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode) throw new IOException("服务返回 HTTP "+(int)response.StatusCode+"，请检查地址、模型名和授权。");
                    string data=Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                    cancel.ThrowIfCancellationRequested();
                    string result=null;
                    try
                    {
                        var choices=Field(serializer.DeserializeObject(data),"choices") as object[];
                        if (choices!=null && choices.Length>0)
                            result=Field(Field(choices[0],"message"),"content") as string;
                    }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                    catch (FormatException) { }
                    if (String.IsNullOrWhiteSpace(result)) throw new IOException("没有收到可显示的文字，请检查接口是否兼容。");
                    return result.Length<=8000 ? result : result.Substring(0,8000)+"\n（仅显示前 8000 字）";
                }
            }
        }

        private static object Field(object node,string key)
        {
            var fields=node as Dictionary<string,object>;
            object value;
            return fields!=null && fields.TryGetValue(key,out value) ? value : null;
        }
    }
}
