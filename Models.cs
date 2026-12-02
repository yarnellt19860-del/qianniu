using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace QianniuFoodHelper
{
    public class PhraseItem
    {
        public string Id { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Keywords { get; set; }
        public string Content { get; set; }
        public int UseCount { get; set; }

        public PhraseItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Category = "常用礼貌语";
            Title = "";
            Keywords = "";
            Content = "";
            UseCount = 0;
        }

        public PhraseItem(string category, string title, string keywords, string content)
        {
            Id = Guid.NewGuid().ToString("N");
            Category = category;
            Title = title;
            Keywords = keywords;
            Content = content;
            UseCount = 0;
        }
    }

    public class AppSettings
    {
        public bool TopMost { get; set; }
        public bool AutoWatchClipboard { get; set; }
        /// <summary>
        /// 0 = 粘贴到目标窗口(手动回车确认)
        /// 1 = 粘贴并自动按 Enter 发送
        /// 2 = 粘贴并自动按 Ctrl+Enter 发送
        /// 3 = 仅复制到剪贴板
        /// </summary>
        public int SendMode { get; set; }
        public bool EnableHotkeys { get; set; }
        public int WindowX { get; set; }
        public int WindowY { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }

        public AppSettings()
        {
            TopMost = true;
            AutoWatchClipboard = true;
            SendMode = 0;
            EnableHotkeys = true;
            WindowX = -1;
            WindowY = -1;
            WindowWidth = 410;
            WindowHeight = 720;
        }
    }

    public class MatchResult
    {
        public PhraseItem Item { get; set; }
        public int Score { get; set; }
        public List<string> HitKeywords { get; set; }

        public MatchResult()
        {
            HitKeywords = new List<string>();
        }
    }

    public static class PhraseStore
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer
        {
            MaxJsonLength = int.MaxValue
        };

        public static string DataDir
        {
            get
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string dir = Path.Combine(exeDir, "data");
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        public static string PhrasesPath
        {
            get { return Path.Combine(DataDir, "phrases.json"); }
        }

        public static string SettingsPath
        {
            get { return Path.Combine(DataDir, "settings.json"); }
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                    AppSettings loaded = Serializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
            }
            catch
            {
            }
            return new AppSettings();
        }

        public static void SaveSettings(AppSettings settings)
        {
            try
            {
                string json = Serializer.Serialize(settings);
                File.WriteAllText(SettingsPath, json, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        public static List<PhraseItem> LoadPhrases()
        {
            try
            {
                if (File.Exists(PhrasesPath))
                {
                    string json = File.ReadAllText(PhrasesPath, Encoding.UTF8);
                    List<PhraseItem> list = Serializer.Deserialize<List<PhraseItem>>(json);
                    if (list != null && list.Count > 0)
                    {
                        foreach (PhraseItem item in list)
                        {
                            if (string.IsNullOrEmpty(item.Id))
                            {
                                item.Id = Guid.NewGuid().ToString("N");
                            }
                            if (item.Category == null) item.Category = "其他";
                            if (item.Title == null) item.Title = "";
                            if (item.Keywords == null) item.Keywords = "";
                            if (item.Content == null) item.Content = "";
                        }
                        return list;
                    }
                }
            }
            catch
            {
            }

            List<PhraseItem> defaults = GetDefaultFoodPhrases();
            SavePhrases(defaults);
            return defaults;
        }

        public static void SavePhrases(List<PhraseItem> phrases)
        {
            string json = Serializer.Serialize(phrases);
            File.WriteAllText(PhrasesPath, json, new UTF8Encoding(false));
        }

        public static List<MatchResult> MatchBuyerMessage(string buyerText, List<PhraseItem> allPhrases, int maxCount)
        {
            List<MatchResult> results = new List<MatchResult>();
            if (string.IsNullOrWhiteSpace(buyerText) || allPhrases == null || allPhrases.Count == 0)
            {
                return results;
            }

            string normalized = NormalizeText(buyerText);
            if (normalized.Length == 0)
            {
                return results;
            }

            char[] separators = new char[] { ' ', ',', '，', ';', '；', '/', '|', '、', '\t', '\r', '\n' };

            foreach (PhraseItem item in allPhrases)
            {
                int score = 0;
                List<string> hits = new List<string>();

                if (!string.IsNullOrWhiteSpace(item.Keywords))
                {
                    string[] kws = item.Keywords.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string rawKw in kws)
                    {
                        string kw = NormalizeText(rawKw);
                        if (kw.Length == 0) continue;

                        if (normalized.Contains(kw))
                        {
                            // 关键词越长，精准度越高，权重越大
                            score += 12 + kw.Length * 4;
                            if (!hits.Contains(rawKw))
                            {
                                hits.Add(rawKw);
                            }
                        }
                    }
                }

                // 标题命中加分
                string normTitle = NormalizeText(item.Title);
                if (normTitle.Length >= 2 && normalized.Contains(normTitle))
                {
                    score += 18;
                    if (!hits.Contains(item.Title))
                    {
                        hits.Add(item.Title);
                    }
                }

                // 若买家提问很短（如直接问“快递”“日期”），允许反查标题包含买家词
                if (score == 0 && normalized.Length >= 2 && normalized.Length <= 6)
                {
                    if (normTitle.Contains(normalized))
                    {
                        score += 10;
                    }
                }

                if (score > 0)
                {
                    // 轻微结合历史常用频次（最多+6分）
                    score += Math.Min(item.UseCount, 6);
                    results.Add(new MatchResult
                    {
                        Item = item,
                        Score = score,
                        HitKeywords = hits
                    });
                }
            }

            return results
                .OrderByDescending(r => r.Score)
                .ThenByDescending(r => r.Item.UseCount)
                .Take(maxCount)
                .ToList();
        }

        private static string NormalizeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            foreach (char c in text.ToLowerInvariant())
            {
                if (!char.IsWhiteSpace(c) && !char.IsPunctuation(c) && !char.IsSymbol(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static void ExportToCsv(string filePath, List<PhraseItem> phrases)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("分类,标题,触发关键词(空格分隔),回复内容");
            foreach (PhraseItem item in phrases)
            {
                sb.AppendLine(string.Format("{0},{1},{2},{3}",
                    EscapeCsv(item.Category),
                    EscapeCsv(item.Title),
                    EscapeCsv(item.Keywords),
                    EscapeCsv(item.Content)));
            }
            // 带 BOM 的 UTF-8，确保 Windows Excel 直接双击打开不乱码
            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        public static List<PhraseItem> ImportFromCsv(string filePath)
        {
            List<PhraseItem> imported = new List<PhraseItem>();
            string text = ReadTextSmartEncoding(filePath);
            List<List<string>> rows = ParseCsv(text);

            for (int i = 0; i < rows.Count; i++)
            {
                List<string> row = rows[i];
                if (row.Count < 4) continue;

                // 跳过表头
                if (i == 0 && (row[0].Contains("分类") || row[1].Contains("标题")))
                {
                    continue;
                }

                string cat = row[0].Trim();
                string title = row[1].Trim();
                string keywords = row[2].Trim();
                string content = row[3].Trim();

                if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(content)) continue;
                if (string.IsNullOrEmpty(cat)) cat = "导入话术";
                if (string.IsNullOrEmpty(title)) title = content.Length > 12 ? content.Substring(0, 12) + "..." : content;

                imported.Add(new PhraseItem(cat, title, keywords, content));
            }
            return imported;
        }

        private static string ReadTextSmartEncoding(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            // UTF-8 BOM
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }
            // 先尝试严格 UTF-8
            try
            {
                UTF8Encoding strictUtf8 = new UTF8Encoding(false, true);
                return strictUtf8.GetString(bytes);
            }
            catch
            {
                // 回退系统默认编码(中文 Windows 下为 GBK/GB2312)
                return Encoding.Default.GetString(bytes);
            }
        }

        private static string EscapeCsv(string field)
        {
            if (field == null) return "";
            if (field.Contains(",") || field.Contains("\"") || field.Contains("\r") || field.Contains("\n"))
            {
                return "\"" + field.Replace("\"", "\"\"") + "\"";
            }
            return field;
        }

        private static List<List<string>> ParseCsv(string content)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> currentRow = new List<string>();
            StringBuilder currentField = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < content.Length; i++)
            {
                char c = content[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '"')
                        {
                            currentField.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        currentRow.Add(currentField.ToString());
                        currentField.Clear();
                    }
                    else if (c == '\r')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '\n') i++;
                        currentRow.Add(currentField.ToString());
                        currentField.Clear();
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else if (c == '\n')
                    {
                        currentRow.Add(currentField.ToString());
                        currentField.Clear();
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
            }

            if (currentField.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(currentField.ToString());
                rows.Add(currentRow);
            }

            return rows;
        }

        public static List<PhraseItem> GetDefaultFoodPhrases()
        {
            return new List<PhraseItem>
            {
                // 1. 发货物流
                new PhraseItem("发货物流", "什么时候发货", "什么时候发 几时发 发货时间 今天发 当天发 多久发 啥时候发",
                    "亲亲您好，当天下午16:00前付款的订单正常当天发出，16:00之后的订单次日按付款顺序发出哦~ 发出后物流信息会在晚上统一更新，请您耐心等待哈！"),
                new PhraseItem("发货物流", "发什么快递", "什么快递 哪家快递 顺丰 京东 邮政 中通 圆通 申通 韵达 快递",
                    "亲亲您好，本店默认根据收货地址智能匹配合作快递（如中通/圆通/韵达等）发货哦，如需指定顺丰或特殊快递，请提前联系我们确认是否需要补差价呢~"),
                new PhraseItem("发货物流", "几天能到货", "几天到 多久到 什么时候到 哪天到 能到吗 时效",
                    "亲亲您好，正常发出后省内1-2天左右、省外2-4天左右送达，偏远地区约4-6天，具体以快递实际派送时效为准哦~"),
                new PhraseItem("发货物流", "修改收货地址", "改地址 换地址 写错了 电话错 改电话 收件人",
                    "亲亲您好，请把您要修改的【新收件人姓名+电话+详细地址】发给我，如果订单还没打单发出，我马上帮您登记备注修改哦！若已发货我也可以帮您联系快递尝试拦截转寄。"),
                new PhraseItem("发货物流", "物流不更新/催件", "不更新 卡住了 没动静 催一下 还没收到 丢件 派送",
                    "亲亲非常抱歉让您久等了！我这边马上帮您核实物流进度并联系快递网点加急催派，有最新进展第一时间回复您，请放心~"),

                // 2. 日期保质期
                new PhraseItem("日期保质期", "生产日期最新吗", "生产日期 日期新 几月份 什么时候生产 临期 新鲜",
                    "亲亲放心哦！本店周转很快，仓库都是按先进先出原则优先发最新批次的生产日期，绝非临期商品，您可以放心拍下品尝~"),
                new PhraseItem("日期保质期", "保质期与储存方式", "保质期 多久 过期 怎么保存 放冰箱 冷藏 冷冻 常温 储存",
                    "亲亲您好，具体保质期和储存方法以商品外包装标注为准哦~ 未开封请置于阴凉干燥处避光保存（需冷藏/冷冻食品请收到后及时放入冰箱），开袋后建议尽快食用口感更佳！"),

                // 3. 配料与食用
                new PhraseItem("配料与食用", "配料表与添加剂", "配料 配料表 成分 添加剂 防腐剂 热量 热量高 含糖 无糖",
                    "亲亲您好，这款产品的完整配料表和营养成分表都展示在商品详情页里哦，真材实料、符合国家食品安全标准，您可以放心选购！如果对某项成分有特殊要求，也可以告诉我帮您核对~"),
                new PhraseItem("配料与食用", "孕妇/小孩/老人能吃吗", "孕妇 怀孕 宝宝 小孩 儿童 哺乳期 老人 糖尿 三高 过敏",
                    "亲亲您好，咱们这款属于普通食品，正常人群均可食用。但考虑到孕妇、婴幼儿或有过敏史/基础疾病（如血糖偏高）的人群饮食比较讲究，建议先核对商品详情页的配料表，并结合个人体质或咨询医生后再决定是否食用哦~"),
                new PhraseItem("配料与食用", "怎么吃/食用方法", "怎么吃 吃法 做法 加热 微波炉 开袋即食 泡水 煮多久",
                    "亲亲您好，商品外包装和详情页都有详细的食用方法说明哦！如果是开袋即食款拆开就能吃，如需加热/冲泡建议按包装推荐的时间和温度操作，风味最好呢~"),
                new PhraseItem("配料与食用", "分量/一袋有多少", "多重 几克 几斤 多少个 几包 分量 规格 包装",
                    "亲亲您好，您拍下的规格选项上标注的克重/袋数就是实际发货规格哦，具体净含量和独立包装情况也可以看下SKU选项图，有需要我也可以帮您推荐合适份量~"),

                // 4. 优惠与活动
                new PhraseItem("优惠与活动", "有没有优惠/便宜点", "便宜 优惠 优惠券 折扣 最低 少点 抹零 活动 买多",
                    "亲亲您好，店铺目前页面显示的就是活动优惠价啦~ 您可以先看看商品页有没有可领取的店铺优惠券或跨店满减活动，领券下单会更划算哦！"),
                new PhraseItem("优惠与活动", "买多有没有赠品", "赠品 送什么 送不送 小样 试吃 多拍",
                    "亲亲您好，具体的满赠活动以商品详情页及下单页面显示的赠品信息为准哦~ 只要满足活动条件，仓库打包时会自动随单附赠的呢！"),
                new PhraseItem("优惠与活动", "好评返现合规婉拒", "好评返现 返现 好评 红包 返几块",
                    "亲亲不好意思呀，平台规定不支持好评返现哦~ 我们都是把利润直接让利在商品价格和品质里了，希望我们的美食能让您吃得开心满意！"),

                // 5. 售后与破损
                new PhraseItem("售后与破损", "收到破损/漏液/胀袋", "破损 碎了 漏了 漏液 漏气 胀袋 涨袋 压扁 坏了 发霉 变质",
                    "亲亲实在太抱歉给您带来不好的体验了！请您先把【快递面单+外箱+破损食品】拍清晰照片发给我，千万不要勉强食用，我核实后第一时间按破损情况为您妥善处理赔付或补发，一定让您满意！"),
                new PhraseItem("售后与破损", "冷链化冻/冰袋化了", "化了 化冻 融化 冰袋 解冻 软了 臭了 热了",
                    "亲亲非常抱歉！由于天气和运输途中的温度变化，冰袋可能会有部分融化。请您先检查一下食品本身有没有变质异味，并拍照发给我，如果已经影响食用，我们绝不推诿，马上按售后标准为您处理！"),
                new PhraseItem("售后与破损", "少发/漏发/发错货", "少发 漏发 少了 没收到 发错 错发 不对",
                    "亲亲实在抱歉是仓库打包疏忽了！麻烦您把【快递面单+收到的全部实物】合拍一张照片发我核对一下，确认少发/发错后，马上为您安排补发或退对应差价哦~"),
                new PhraseItem("售后与破损", "口味不合/食品退换说明", "不好吃 难吃 退货 退换 七天无理由 不想要 口味",
                    "亲亲很抱歉这款口味没能合您的心意~ 食品属于特殊商品，如果未拆封且不影响二次销售，我们可以协助您了解退换流程；如果是已经拆封食用了，麻烦告诉我具体是哪方面不满意，我尽力帮您协商一个舒心的解决方案！"),
                new PhraseItem("售后与破损", "安抚情绪/核实处理中", "差评 投诉 举报 骗子 太慢 生气 垃圾 坑人",
                    "亲亲您先消消气，非常理解您的心情，遇到这种事确实让人不开心！您放心，这件事我来一对一为您跟进处理，绝不敷衍您，给我两分钟核实清楚马上给您一个满意的答复好吗？"),

                // 6. 常用礼貌语
                new PhraseItem("常用礼貌语", "热情欢迎语", "在吗 你好 您好 有人吗 客服",
                    "亲亲您好呀，欢迎光临！请问您看中哪款美食，或者有什么我可以帮到您的呢？随时告诉我哦~"),
                new PhraseItem("常用礼貌语", "稍等核实中", "帮我查 查一下 核实 看看 订单",
                    "好的亲亲，收到您的信息啦！我这边马上帮您查询核实，请您稍等1分钟左右哦~"),
                new PhraseItem("常用礼貌语", "感谢下单/祝用餐愉快", "拍了 下单了 谢谢 好的 收到 辛苦",
                    "感谢亲亲的信任和支持呀！收到货后有任何问题随时联系我们，祝您用餐愉快，生活甜甜美美哒~"),
                new PhraseItem("常用礼貌语", "结束礼貌道别", "没事了 拜拜 再见 好了 可以了",
                    "不客气亲亲，能帮到您我很开心！以后嘴馋想吃零食随时来找我哦，祝您今天心情美美哒~")
            };
        }
    }
}
