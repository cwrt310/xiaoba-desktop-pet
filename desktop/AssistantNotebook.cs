using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private AssistantModel previewRequest;
        private CancellationTokenSource sending;
        private bool fromDiary,answered;
        private bool HasModelDraft
        {
            get { return assistantOpen && !answered && !String.IsNullOrWhiteSpace(Part<TextBox>("ModelQuestion").Text); }
        }

        private void InitNotebook()
        {
            ClickOn("WriteDiary",WriteDiary);
            ClickOn("ClearDiary",delegate { ClearDiaryPage(); ShowDiaryChoices(); });
            ClickOn("PolishDiary",delegate {
                string page=Part<TextBlock>("DiaryBody").Text;
                if (!Permissions.Diary || String.IsNullOrEmpty(page)) return;
                if (Part<TextBox>("ModelQuestion").Text.Length>0 || sending!=null)
                {
                    Label("DiaryHint","模型问答中还有内容，请先确认或清除后再试。");
                    return;
                }
                fromDiary=true;
                Part<TextBox>("ModelQuestion").Text="请用小巴的口吻润色下面这篇陪伴日记，保留事实，不补写未经提及的经历。\n\n"+page;
                AssistantPage(2);
            });
            Part<CheckBox>("EnableModel").Click+=delegate {
                if (!ModelEnabled) CloseModel();
                else
                {
                    ShowPart("ModelConfig",true);
                    ResetPreview();
                    AssistantBadge();
                }
            };
            Part<TextBox>("ModelUrl").TextChanged+=delegate { Part<PasswordBox>("ModelKey").Clear(); ResetPreview(); };
            Part<TextBox>("ModelId").TextChanged+=delegate { ResetPreview(); };
            Part<TextBox>("ModelQuestion").TextChanged+=delegate { answered=false; ResetPreview(); };
            Part<PasswordBox>("ModelKey").PasswordChanged+=delegate { ResetPreview(); };
            ClickOn("ModelSend",PreviewModel);
            ClickOn("ModelConfirm",SendModel);
            ClickOn("ModelCancel",delegate { CancelModel(); });
            ClickOn("ModelClear",ClearTurn);
            ResetPreview();
        }

        private void ClearDiaryPage()
        {
            Part<StackPanel>("DiaryFacts").Children.Clear();
            Label("DiaryBody","");
            ShowPart("DiaryPaper",false);
            ShowPart("ClearDiary",false);
            if (fromDiary) ClearTurn();
        }

        private void ShowDiaryChoices()
        {
            var facts=Part<StackPanel>("DiaryFacts");
            bool available=Permissions.Diary && !book.Unavailable && book.Items.Any();
            Part<Button>("WriteDiary").Content=!Permissions.Diary ? "管理日记权限" :
                !available ? "去保存记忆" : "在本机生成";
            Label("DiaryHint",!Permissions.Diary ? "允许后可选择长期记忆，在本机写一页日记。" :
                book.Unavailable ? "记忆暂时不可用，请重新打开感知与记忆。" :
                !available ? "先存下一件你想让我记住的事吧。" :
                "选 1 至 3 条记忆，结合今天的专注统计写成日记。离开助手时清除，不自动发给模型。");
            if (!available || facts.Children.Count>0) return;
            foreach (var item in book.Items)
            {
                var check=new CheckBox { Tag=item.Id,Content=new TextBlock { Text=item.Text,
                    TextWrapping=TextWrapping.Wrap,FontSize=13,Margin=new Thickness(0,0,6,0) },
                    Margin=new Thickness(1,6,1,6) };
                check.Click+=delegate {
                    if (facts.Children.OfType<CheckBox>().Count(x=>x.IsChecked==true)>3)
                    {
                        check.IsChecked=false;
                        Label("DiaryHint","一页最多选三条，可以先取消一条再选。");
                        return;
                    }
                    Label("DiaryBody","");
                    ShowPart("DiaryPaper",false);
                    if (fromDiary) ClearTurn();
                };
                facts.Children.Add(check);
            }
        }

        private void WriteDiary()
        {
            if (!Permissions.Diary) { AssistantPage(3); return; }
            if (book.Unavailable || !book.Items.Any()) { EditMemories(); return; }
            var ids=Part<StackPanel>("DiaryFacts").Children.OfType<CheckBox>().Where(b=>b.IsChecked==true)
                .Select(b=>(string)b.Tag).ToArray();
            var selected=book.Items.Where(i=>ids.Contains(i.Id)).Select(i=>i.Text).Take(3).ToArray();
            if (selected.Length==0) { Label("DiaryHint","选一条想写进日记的记忆吧。"); return; }
            var utc=DateTime.UtcNow;
            var clock=model.Clock;
            int minutes=clock.TodayMinutes(utc);
            var intro=clock.Unavailable ? "今天，想和你一起翻翻我们的小本子。" :
                minutes>0 ? "今天陪你专注了 "+clock.TodayRounds(utc)+" 轮，一共 "+minutes+" 分钟。把这段安静的时间记在这里。" :
                "今天留点时间，和你一起回看那些值得记住的小事。";
            string notes=(selected.Length==1 ? "你曾让我记住这样一件事。" : "翻到你留下的几条小记，我把它们抄在了一起。")+
                "\n"+String.Join("\n",selected.Select(s=>"「"+s+"」"));
            Label("DiaryDate",utc.ToLocalTime().ToString("M 月 d 日")+"   ·   "+PetName+"的陪伴日记");
            Label("DiaryBody",intro+"\n\n"+notes+"\n\n"+(utc.ToLocalTime().Hour>=19 ?
                "今天就写到这里。窗边的灯亮着，等你回来。" : "等你忙完，我们再去窗边坐一会儿吧。"));
            ShowPart("DiaryPaper",true);
            ShowPart("ClearDiary",true);
            Part<Border>("DiaryPaper").BringIntoView();
        }

        private bool ModelEnabled { get { return Part<CheckBox>("EnableModel").IsChecked==true; } }

        private void ResetPreview()
        {
            if (sending!=null) return;
            previewRequest=null;
            Label("ModelHint",ModelEnabled ? "确认服务地址和正文后，再点一次才会发送。只接收文字回答，不执行任何指令。" :
                "连接已关闭。可先编辑正文，开启后再预览。离开助手时清除内容。");
            var submit=Part<Button>("ModelSend");
            submit.Content="预览请求";
            submit.IsEnabled=ModelEnabled;
            ShowPart("ModelCancel",false);
            ShowPart("ModelConfirm",false);
        }

        private void ModelBusy(bool busy)
        {
            foreach(string name in new[]{"ModelQuestion","ModelUrl","ModelId","ModelKey","ModelSend"})
                Part<FrameworkElement>(name).IsEnabled=!busy;
            ShowPart("ModelCancel",busy);
            ShowPart("ModelConfirm",false);
        }

        private void CancelModel()
        {
            var request=sending;
            sending=null;
            if (request!=null) request.Cancel();
            ModelBusy(false);
            ResetPreview();
            if (request!=null) Label("ModelHint","已停止等待。服务可能已经收到本次请求。");
        }

        private void ClearTurn()
        {
            fromDiary=false;
            CancelModel();
            Part<TextBox>("ModelQuestion").Clear();
            Label("ModelAnswer","");
            ShowPart("ModelAnswer",false);
        }

        private void CloseModel()
        {
            Part<CheckBox>("EnableModel").IsChecked=false;
            ClearTurn();
            Part<PasswordBox>("ModelKey").Clear();
            Part<TextBox>("ModelId").Clear();
            Part<TextBox>("ModelUrl").Text="http://127.0.0.1:11434/v1";
            ShowPart("ModelConfig",false);
            ResetPreview();
            AssistantBadge();
        }

        private void PreviewModel()
        {
            if (!ModelEnabled || sending!=null || !assistantOpen || assistantPage!=2) return;
            var button=Part<Button>("ModelSend");
            if (previewRequest==null)
            {
                try
                {
                    previewRequest=new AssistantModel(Part<TextBox>("ModelUrl").Text,
                        Part<TextBox>("ModelId").Text,Part<TextBox>("ModelQuestion").Text);
                }
                catch (ArgumentException e) { Label("ModelHint",e.Message); return; }
                bool hasKey;
                using (var key=Part<PasswordBox>("ModelKey").SecurePassword) hasKey=key.Length>0;
                Label("ModelHint",(previewRequest.Local ? "本机接口" : "将向外部服务发送，请确认隐私和费用")+
                    "   ·   "+previewRequest.Name+"\n"+previewRequest.Address.AbsoluteUri+"\n"+
                    "上方正文 "+previewRequest.Prompt.Length+" 字，"+(hasKey ?
                    "附带密钥。" : "未附密钥。"));
                button.IsEnabled=false;
                Part<Button>("ModelConfirm").Content=previewRequest.Local ? "确认发送到本机" : "确认发送至外部服务";
                ShowPart("ModelConfirm",true);
                ShowPart("ModelCancel",true);
                button.BringIntoView();
                return;
            }
        }

        private async void SendModel()
        {
            if (previewRequest==null || !ModelEnabled || sending!=null || !assistantOpen || assistantPage!=2) return;
            var payload=previewRequest;
            var request=new CancellationTokenSource();
            sending=request;
            ModelBusy(true);
            Label("ModelHint","等待模型回答，最多 60 秒。");
            ShowPart("ModelAnswer",false);
            string result=null,problem=null;
            try { result=await payload.SendAsync(Part<PasswordBox>("ModelKey").Password,request.Token); }
            catch (OperationCanceledException) { problem="等待超时，已停止请求。"; }
            catch (IOException e) { problem=e.Message; }
            catch (Exception) { problem="没有取得回答，请检查服务是否已启动、地址和模型名是否正确。"; }
            finally { request.Dispose(); }
            if (closed || sending!=request) return;
            sending=null;
            ModelBusy(false);
            ResetPreview();
            answered=result!=null;
            Label("ModelHint",problem ?? "本次回答来自 "+payload.Name+"，仅在当前助手中显示。");
            Label("ModelAnswer",result);
            ShowPart("ModelAnswer",result!=null);
            if (assistantPage==2) Part<TextBlock>("ModelHint").BringIntoView();
        }
    }
}
