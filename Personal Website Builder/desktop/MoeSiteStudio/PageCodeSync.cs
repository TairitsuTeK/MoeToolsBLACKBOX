using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MoeSiteStudio;

/// <summary>
/// 「页面代码」双向同步辅助：解析完整的 HTML / CSS / JS 代码，把用户对代码的修改映射回项目模型。
/// CSS / JS 使用 @moesite 标记区分「公共自动生成 / 站点自定义 / 本页专属」区域。
/// </summary>
internal static class PageCodeSync
{
    public const string CssCommonMarker = "/* @moesite:common:css */";
    public const string CssSiteMarker = "/* @moesite:site:css */";
    public const string CssPageMarker = "/* @moesite:page:css */";
    public const string JsCommonMarker = "/* @moesite:common:js */";
    public const string JsSiteMarker = "/* @moesite:site:js */";
    public const string JsPageMarker = "/* @moesite:page:js */";

    public sealed class HtmlSection
    {
        public string Id = "";
        public string Type = "";
        public string OpenTag = "";
        public string Inner = "";
    }

    public static List<HtmlSection> ExtractSections(string html)
    {
        var list = new List<HtmlSection>();
        if (string.IsNullOrEmpty(html)) return list;
        int pos = 0;
        while (pos < html.Length)
        {
            int idx = html.IndexOf("<section", pos, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) break;
            int after = idx + 8;
            if (after < html.Length && !char.IsWhiteSpace(html[after]) && html[after] != '>') { pos = after; continue; }
            int tagEnd = html.IndexOf('>', idx);
            if (tagEnd < 0) break;
            string open = html.Substring(idx, tagEnd - idx + 1);
            string id = Attr(open, "data-block-id");
            if (string.IsNullOrEmpty(id)) { pos = tagEnd + 1; continue; }
            int depth = 1;
            int scan = tagEnd + 1;
            int closeStart = -1;
            while (scan < html.Length)
            {
                int nextOpen = html.IndexOf("<section", scan, StringComparison.OrdinalIgnoreCase);
                int nextClose = html.IndexOf("</section>", scan, StringComparison.OrdinalIgnoreCase);
                if (nextClose < 0) break;
                if (nextOpen >= 0 && nextOpen < nextClose)
                {
                    int afterOpen = nextOpen + 8;
                    if (afterOpen < html.Length && (char.IsWhiteSpace(html[afterOpen]) || html[afterOpen] == '>')) depth++;
                    scan = afterOpen;
                }
                else
                {
                    depth--;
                    if (depth == 0) { closeStart = nextClose; scan = nextClose + 10; break; }
                    scan = nextClose + 10;
                }
            }
            if (closeStart < 0) break;
            list.Add(new HtmlSection
            {
                Id = id,
                Type = Attr(open, "data-block-type"),
                OpenTag = open,
                Inner = html.Substring(tagEnd + 1, closeStart - (tagEnd + 1)),
            });
            pos = closeStart + 10;
        }
        return list;
    }

    /// <summary>按 3 个 @moesite 标记拆分文本（公共 / 站点自定义 / 本页专属）。</summary>
    public static bool SplitThreeSections(string text, string m1, string m2, string m3, out string first, out string second, out string third)
    {
        first = second = third = "";
        if (string.IsNullOrEmpty(text)) return false;
        int i1 = text.IndexOf(m1, StringComparison.Ordinal);
        int i2 = text.IndexOf(m2, StringComparison.Ordinal);
        int i3 = text.IndexOf(m3, StringComparison.Ordinal);
        if (i1 < 0 || i2 < 0 || i3 < 0 || !(i1 < i2 && i2 < i3)) return false;
        first = text.Substring(i1 + m1.Length, i2 - (i1 + m1.Length)).Trim();
        second = text.Substring(i2 + m2.Length, i3 - (i2 + m2.Length)).Trim();
        third = text.Substring(i3 + m3.Length).Trim();
        return true;
    }

    /// <summary>提取 HTML 里指定 id 的 style / script 标签内容（找不到返回 null）。</summary>
    public static string ExtractTagContent(string html, string tag, string id)
    {
        if (string.IsNullOrEmpty(html)) return null;
        var m = Regex.Match(html, $"<{tag}\\b[^>]*\\bid\\s*=\\s*\"{Regex.Escape(id)}\"[^>]*>([\\s\\S]*?)</{tag}>", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>拆分顶层 CSS 规则（用于把对公共样式的修改提取为本页覆盖规则）。</summary>
    public static List<string> SplitCssRules(string css)
    {
        var rules = new List<string>();
        if (string.IsNullOrEmpty(css)) return rules;
        int i = 0, start = 0, depth = 0;
        bool inStr = false, inComment = false;
        char quote = '\0';
        while (i < css.Length)
        {
            char c = css[i];
            char n = i + 1 < css.Length ? css[i + 1] : '\0';
            if (inComment)
            {
                if (c == '*' && n == '/') { inComment = false; i += 2; continue; }
                i++;
                continue;
            }
            if (inStr)
            {
                if (c == '\\') { i += 2; continue; }
                if (c == quote) inStr = false;
                i++;
                continue;
            }
            if (c == '/' && n == '*') { inComment = true; i += 2; continue; }
            if (c == '"' || c == '\'') { inStr = true; quote = c; i++; continue; }
            if (c == '{') { depth++; i++; continue; }
            if (c == '}')
            {
                depth--;
                i++;
                if (depth == 0)
                {
                    var rule = css.Substring(start, i - start).Trim();
                    if (rule.Length > 0) rules.Add(rule);
                    start = i;
                }
                continue;
            }
            if (depth == 0 && c == ';')
            {
                var stmt = css.Substring(start, i - start).Trim();
                if (stmt.StartsWith("@")) rules.Add(stmt + ";");
                start = i + 1;
            }
            i++;
        }
        return rules;
    }

    public static string NormalizeRule(string rule) => Regex.Replace(rule ?? "", @"\s+", " ").Trim();

    public static string Attr(string attrs, string name)
    {
        if (string.IsNullOrEmpty(attrs)) return "";
        var m = Regex.Match(attrs, name + @"\s*=\s*""([^""]*)""", RegexOptions.IgnoreCase);
        if (m.Success) return WebUtility.HtmlDecode(m.Groups[1].Value);
        m = Regex.Match(attrs, name + @"\s*=\s*'([^']*)'", RegexOptions.IgnoreCase);
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : "";
    }

    public static string Unescape(string text) => WebUtility.HtmlDecode(text ?? "");

    private static JsonObject PropsOf(JsonObject block)
    {
        if (block["props"] is JsonObject p) return p;
        var np = new JsonObject();
        block["props"] = np;
        return np;
    }

    private static void SetTextEffect(JsonObject p, string effect)
    {
        if (string.IsNullOrEmpty(effect)) p.Remove("textEffect");
        else p["textEffect"] = effect;
    }

    private static string PlainFromInner(string raw, out bool complex)
    {
        var t = (raw ?? "").Trim();
        var tw = Regex.Match(t, "^<span class=\"fx-type-text\">([\\s\\S]*?)</span>$", RegexOptions.IgnoreCase);
        if (tw.Success) t = tw.Groups[1].Value;
        complex = Regex.IsMatch(t, "<[a-zA-Z!/]");
        return complex ? t : WebUtility.HtmlDecode(t);
    }

    /// <summary>把编辑后的组件内部 HTML 同步回区块属性；无法结构化解析时保存为 rawInnerHtml 原样渲染。</summary>
    public static bool SyncBlockInner(JsonObject block, string innerHtml)
    {
        var props = PropsOf(block);
        var type = J.S(block, "type");
        bool ok = type switch
        {
            "heading" => SyncHeading(props, innerHtml),
            "paragraph" => SyncParagraph(props, innerHtml),
            "quote" => SyncQuote(props, innerHtml),
            "button" => SyncButton(props, innerHtml),
            "image" => SyncImage(props, innerHtml),
            "card" => SyncCard(props, innerHtml),
            "list" => SyncList(props, innerHtml),
            "code" => SyncCode(props, innerHtml),
            "links" => SyncLinks(props, innerHtml),
            "gallery" => SyncGallery(props, innerHtml),
            "spacer" => SyncSpacer(props, innerHtml),
            "colorblock" => SyncColorblock(props, innerHtml),
            "html" => SyncHtml(props, innerHtml),
            _ => false,
        };
        if (ok) props.Remove("rawInnerHtml");
        else props["rawInnerHtml"] = innerHtml;
        return ok;
    }

    private static string EffectFromClasses(string cls)
        => cls.Contains("fx-typewriter-el") ? "typewriter" : cls.Contains("fx-text-gradient") ? "gradienttext" : "";

    private static bool SyncHeading(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"<h([1-3])\b([^>]*)>([\s\S]*?)</h\1>", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        var cls = Attr(m.Groups[2].Value, "class");
        var text = PlainFromInner(m.Groups[3].Value, out var complex);
        if (complex) return false;
        p["level"] = int.Parse(m.Groups[1].Value);
        p["text"] = text;
        SetTextEffect(p, EffectFromClasses(cls));
        return true;
    }

    private static bool SyncParagraph(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"<p\b([^>]*)>([\s\S]*?)</p>", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        var attrs = m.Groups[1].Value;
        var cls = Attr(attrs, "class");
        var text = PlainFromInner(m.Groups[2].Value, out var complex);
        if (complex) return false;
        var sm = Regex.Match(cls, @"paragraph-(sm|md|lg)");
        p["size"] = sm.Success ? sm.Groups[1].Value : "md";
        p["text"] = text;
        SetTextEffect(p, EffectFromClasses(cls));
        // 解析内联文字颜色 / 字号
        var style = Attr(attrs, "style");
        var cm = Regex.Match(style, @"color:\s*(#[0-9a-fA-F]{3,8})");
        if (cm.Success) p["color"] = cm.Groups[1].Value; else p.Remove("color");
        var fm = Regex.Match(style, @"font-size:\s*(\d+)px");
        if (fm.Success) p["fontSize"] = int.Parse(fm.Groups[1].Value); else p.Remove("fontSize");
        return true;
    }

    private static bool SyncQuote(JsonObject p, string inner)
    {
        var pm = Regex.Match(inner, @"<p class=""quote-text([^""]*)""[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase);
        if (!pm.Success) return false;
        var text = PlainFromInner(pm.Groups[2].Value, out var complex);
        if (complex) return false;
        p["text"] = text;
        SetTextEffect(p, EffectFromClasses(pm.Groups[1].Value));
        var cm = Regex.Match(inner, @"<footer class=""quote-cite"">—\s*([\s\S]*?)</footer>", RegexOptions.IgnoreCase);
        p["cite"] = cm.Success ? Unescape(cm.Groups[1].Value).Trim() : "";
        return true;
    }

    private static bool SyncButton(JsonObject p, string inner)
    {
        var am = Regex.Match(inner, @"<a\b([^>]*)>", RegexOptions.IgnoreCase);
        if (!am.Success) return false;
        var aattr = am.Groups[1].Value;
        var acls = Attr(aattr, "class");
        var lm = Regex.Match(inner, @"<span class=""btn-label([^""]*)""[^>]*>([\s\S]*?)</span>", RegexOptions.IgnoreCase);
        if (!lm.Success) return false;
        var label = PlainFromInner(lm.Groups[2].Value, out var complex);
        if (complex) return false;
        p["label"] = label;
        p["href"] = Attr(aattr, "href");
        p["style"] = acls.Contains("btn-soft") ? "soft" : acls.Contains("btn-ghost") ? "ghost" : "primary";
        SetTextEffect(p, EffectFromClasses(lm.Groups[1].Value));
        return true;
    }

    private static bool SyncImage(JsonObject p, string inner)
    {
        if (!inner.Contains("image-figure")) return false;
        var im = Regex.Match(inner, @"<img\b([^>]*)>", RegexOptions.IgnoreCase);
        if (im.Success)
        {
            var ia = im.Groups[1].Value;
            p["src"] = Attr(ia, "src");
            p["alt"] = Attr(ia, "alt");
        }
        else if (inner.Contains("image-placeholder"))
        {
            p["src"] = "";
        }
        else
        {
            return false;
        }
        var capm = Regex.Match(inner, @"<figcaption class=""image-caption"">([\s\S]*?)</figcaption>", RegexOptions.IgnoreCase);
        p["caption"] = capm.Success ? Unescape(capm.Groups[1].Value).Trim() : "";
        return true;
    }

    private static bool SyncCard(JsonObject p, string inner)
    {
        if (!inner.Contains("class=\"card")) return false;
        string Pick(string pattern)
        {
            var m = Regex.Match(inner, pattern, RegexOptions.IgnoreCase);
            return m.Success ? PlainFromInner(m.Groups[1].Value, out var complex) : "";
        }
        var title = Pick(@"<h3 class=""card-title""[^>]*>([\s\S]*?)</h3>");
        var text = Pick(@"<p class=""card-text""[^>]*>([\s\S]*?)</p>");
        if (Regex.IsMatch(title + text, "<[a-zA-Z!/]")) return false;
        p["title"] = title;
        p["text"] = text;
        var im = Regex.Match(inner, @"<img\b([^>]*)>", RegexOptions.IgnoreCase);
        p["image"] = im.Success ? Attr(im.Groups[1].Value, "src") : "";
        var lm = Regex.Match(inner, @"<span class=""card-link-label"">([\s\S]*?)</span>", RegexOptions.IgnoreCase);
        p["linkLabel"] = lm.Success ? Unescape(lm.Groups[1].Value).Trim() : "";
        var hm = Regex.Match(inner, @"<a class=""card-link"" href=""([^""]*)""", RegexOptions.IgnoreCase);
        p["href"] = hm.Success ? Unescape(hm.Groups[1].Value) : "";
        return true;
    }

    private static bool SyncList(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"<(ul|ol)[^>]*class=""md-list""[^>]*>([\s\S]*?)</\1>", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        p["ordered"] = m.Groups[1].Value.Equals("ol", StringComparison.OrdinalIgnoreCase);
        var items = Regex.Matches(m.Groups[2].Value, @"<li\b[^>]*>([\s\S]*?)</li>", RegexOptions.IgnoreCase)
            .Cast<Match>().Select(x => Unescape(x.Groups[1].Value).Trim()).ToList();
        p["items"] = string.Join("\n", items);
        return true;
    }

    private static bool SyncCode(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"<pre class=""code-block""([^>]*)><code>([\s\S]*?)</code></pre>", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        p["language"] = Attr(m.Groups[1].Value, "data-lang");
        p["code"] = Unescape(m.Groups[2].Value);
        return true;
    }

    private static bool SyncLinks(JsonObject p, string inner)
    {
        if (!inner.Contains("link-pills")) return false;
        var lines = new List<string>();
        foreach (Match m in Regex.Matches(inner, @"<a class=""link-pill"" href=""([^""]*)""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase))
        {
            var href = Unescape(m.Groups[1].Value).Trim();
            var label = Unescape(Regex.Replace(m.Groups[2].Value, "<[^>]+>", "")).Trim();
            lines.Add((label.Length > 0 ? label : href) + " | " + href);
        }
        p["items"] = string.Join("\n", lines);
        return true;
    }

    private static bool SyncGallery(JsonObject p, string inner)
    {
        if (!inner.Contains("gallery-grid")) return false;
        var lines = new List<string>();
        foreach (Match fm in Regex.Matches(inner, @"<figure class=""gallery-item"">([\s\S]*?)</figure>", RegexOptions.IgnoreCase))
        {
            var block = fm.Groups[1].Value;
            var im = Regex.Match(block, @"<img\b([^>]*)>", RegexOptions.IgnoreCase);
            if (!im.Success) continue;
            var src = Attr(im.Groups[1].Value, "src").Trim();
            if (src.Length == 0) continue;
            var cap = Regex.Match(block, @"<figcaption class=""gallery-caption"">([\s\S]*?)</figcaption>", RegexOptions.IgnoreCase);
            var caption = cap.Success ? Unescape(cap.Groups[1].Value).Trim() : Attr(im.Groups[1].Value, "alt").Trim();
            lines.Add(caption.Length > 0 ? src + " | " + caption : src);
        }
        p["items"] = string.Join("\n", lines);
        return true;
    }

    private static bool SyncSpacer(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"class=""spacer""[^>]*style=""height:\s*(\d+)px", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        p["height"] = int.Parse(m.Groups[1].Value);
        return true;
    }

    private static bool SyncColorblock(JsonObject p, string inner)
    {
        var m = Regex.Match(inner, @"class=""solid-colorbox""[^>]*style=""background:\s*([^;]+);\s*min-height:\s*(\d+)px;\s*border-radius:\s*(\d+)px;", RegexOptions.IgnoreCase);
        if (!m.Success) return false;
        p["color"] = m.Groups[1].Value.Trim();
        p["height"] = int.Parse(m.Groups[2].Value);
        p["radius"] = int.Parse(m.Groups[3].Value);
        return true;
    }

    private static bool SyncHtml(JsonObject p, string inner)
    {
        p["html"] = inner.Trim();
        return true;
    }
}
