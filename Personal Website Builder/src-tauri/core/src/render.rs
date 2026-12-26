//! 静态网站渲染：把项目数据变成 HTML / CSS / JS。
//!
//! 本地预览服务与导出功能共用这里的函数，所以「预览所见 = 导出所得」，
//! 不存在另一套只用于画布预览的假渲染。

use crate::models::*;
use crate::validate;
use serde_json::Value;
use std::fmt::Write as _;

const SITE_CSS_TEMPLATE: &str = include_str!("assets/site.css");
const SITE_JS: &str = include_str!("assets/site.js");
const THEME_VARS_MARKER: &str = "{{THEME_VARS}}";

const FONT_ROUNDED: &str = r#""YouYuan", "幼圆", "Yuanti SC", "Hiragino Maru Gothic ProN", "Microsoft YaHei UI", "PingFang SC", "Segoe UI", sans-serif"#;
const FONT_MODERN: &str = r#""Segoe UI", "Microsoft YaHei UI", "PingFang SC", "Noto Sans SC", "Helvetica Neue", Arial, sans-serif"#;
const FONT_SERIF: &str = r#"Georgia, "Times New Roman", "Songti SC", "SimSun", "Noto Serif SC", serif"#;
const FONT_HAND: &str = r#""Segoe Print", "Comic Sans MS", "KaiTi", "楷体", "STKaiti", cursive"#;

// ---------------------------------------------------------------------------
// 主题解析与颜色工具
// ---------------------------------------------------------------------------

/// 经过校验与补全的主题（无效颜色会回退到默认值，保证渲染结果总是合法）。
#[derive(Debug, Clone, PartialEq)]
pub struct ResolvedTheme {
    pub mode: String,
    pub primary: String,
    pub accent: String,
    pub background: String,
    pub surface: String,
    pub text: String,
    pub muted: String,
    pub font: String,
    pub on_primary: String,
}

impl ResolvedTheme {
    pub fn from_settings(settings: &SiteSettings) -> Self {
        let t = &settings.theme;
        let primary = normalize_hex(&t.primary).unwrap_or_else(|| DEFAULT_PRIMARY.to_string());
        let accent = normalize_hex(&t.accent).unwrap_or_else(|| DEFAULT_ACCENT.to_string());
        let background =
            normalize_hex(&t.background).unwrap_or_else(|| DEFAULT_BACKGROUND.to_string());
        let surface = normalize_hex(&t.surface).unwrap_or_else(|| DEFAULT_SURFACE.to_string());
        let text = normalize_hex(&t.text).unwrap_or_else(|| DEFAULT_TEXT.to_string());
        let muted = normalize_hex(&t.muted).unwrap_or_else(|| DEFAULT_MUTED.to_string());
        let mode = if t.mode == "dark" { "dark" } else { "light" };
        let font = if validate::VALID_FONTS.contains(&t.font.as_str()) {
            t.font.clone()
        } else {
            DEFAULT_FONT.to_string()
        };
        let on_primary = best_on_color(&primary).to_string();
        Self {
            mode: mode.to_string(),
            primary,
            accent,
            background,
            surface,
            text,
            muted,
            font,
            on_primary,
        }
    }
}

/// 把 `#rgb` / `#rgba` / `#rrggbb` / `#rrggbbaa` 规范化为 `#rrggbb`。
pub fn normalize_hex(input: &str) -> Option<String> {
    let hex = input.trim().strip_prefix('#')?;
    if !hex.chars().all(|c| c.is_ascii_hexdigit()) {
        return None;
    }
    let lower = hex.to_ascii_lowercase();
    let full: String = match lower.len() {
        3 | 4 => lower.chars().take(3).flat_map(|c| [c, c]).collect::<String>(),
        6 => lower,
        8 => lower[..6].to_string(),
        _ => return None,
    };
    Some(format!("#{full}"))
}

/// 十六进制颜色 → (r, g, b)。无效输入返回黑色。
pub fn hex_to_rgb(hex: &str) -> (u8, u8, u8) {
    let normalized = normalize_hex(hex).unwrap_or_else(|| "#000000".to_string());
    let r = u8::from_str_radix(&normalized[1..3], 16).unwrap_or(0);
    let g = u8::from_str_radix(&normalized[3..5], 16).unwrap_or(0);
    let b = u8::from_str_radix(&normalized[5..7], 16).unwrap_or(0);
    (r, g, b)
}

fn relative_luminance(rgb: (u8, u8, u8)) -> f64 {
    fn channel(c: u8) -> f64 {
        let s = c as f64 / 255.0;
        if s <= 0.039_28 {
            s / 12.92
        } else {
            ((s + 0.055) / 1.055).powf(2.4)
        }
    }
    0.2126 * channel(rgb.0) + 0.7152 * channel(rgb.1) + 0.0722 * channel(rgb.2)
}

/// 在给定底色上选择对比度更高的文字颜色（深紫或纯白）。
pub fn best_on_color(hex: &str) -> &'static str {
    if relative_luminance(hex_to_rgb(hex)) > 0.32 {
        "#2b2140"
    } else {
        "#ffffff"
    }
}

fn font_stack(font: &str) -> &'static str {
    match font {
        "modern" => FONT_MODERN,
        "serif" => FONT_SERIF,
        "hand" => FONT_HAND,
        _ => FONT_ROUNDED,
    }
}

/// HTML 转义，防止文本破坏标签结构。
pub fn html_escape(input: &str) -> String {
    let mut out = String::with_capacity(input.len() + 8);
    for ch in input.chars() {
        match ch {
            '&' => out.push_str("&amp;"),
            '<' => out.push_str("&lt;"),
            '>' => out.push_str("&gt;"),
            '"' => out.push_str("&quot;"),
            '\'' => out.push_str("&#39;"),
            _ => out.push(ch),
        }
    }
    out
}

// ---------------------------------------------------------------------------
// 页面与链接解析
// ---------------------------------------------------------------------------

/// 首页固定导出为 `index.html`，其它页面为 `<slug>.html`。
pub fn page_file_name(page: &Page) -> String {
    if page.is_home {
        return "index.html".to_string();
    }
    let slug = page.slug.trim();
    if validate::is_valid_slug(slug) && slug != "index" {
        return format!("{slug}.html");
    }
    // 别名不合法时（例如手改坏了 project.json）用 id 兜底，保证仍能导出
    let cleaned: String = page
        .id
        .chars()
        .filter(|c| c.is_ascii_alphanumeric() || *c == '-')
        .collect::<String>()
        .to_ascii_lowercase();
    let suffix = cleaned.trim_matches('-');
    if suffix.is_empty() {
        "page-extra.html".to_string()
    } else {
        format!("page-{suffix}.html")
    }
}

pub fn home_page(project: &Project) -> Option<&Page> {
    project
        .pages
        .iter()
        .find(|p| p.is_home)
        .or_else(|| project.pages.first())
}

/// 根据文件名（如 `index.html` / `about.html`）查找页面。
pub fn page_by_file<'a>(project: &'a Project, file: &str) -> Option<&'a Page> {
    project.pages.iter().find(|p| page_file_name(p) == file)
}

/// 解析链接：
/// - `page:<slug>` 或直接写页面别名 → 对应页面的 HTML 文件名
/// - `#锚点`、`http(s)://`、`mailto:`、`tel:` 原样保留
/// - 危险协议（javascript: 等）替换为 `#`
pub fn resolve_href(href: &str, project: &Project) -> String {
    let h = href.trim();
    if h.is_empty() {
        return "#".to_string();
    }
    if let Some(slug) = h.strip_prefix("page:") {
        let slug = slug.trim();
        return project
            .pages
            .iter()
            .find(|p| p.slug == slug)
            .map(page_file_name)
            .unwrap_or_else(|| "#".to_string());
    }
    if !validate::is_safe_href(h) {
        return "#".to_string();
    }
    let lower = h.to_ascii_lowercase();
    if h.starts_with('#')
        || lower.starts_with("http://")
        || lower.starts_with("https://")
        || lower.starts_with("mailto:")
        || lower.starts_with("tel:")
    {
        return h.to_string();
    }
    if let Some(p) = project.pages.iter().find(|p| p.slug == h) {
        return page_file_name(p);
    }
    h.to_string()
}

/// 解析图片地址：空或危险协议返回空字符串。
fn resolve_media_src(src: &str) -> String {
    let s = src.trim();
    if s.is_empty() || !validate::is_safe_href(s) {
        return String::new();
    }
    s.to_string()
}

// ---------------------------------------------------------------------------
// 页面 HTML
// ---------------------------------------------------------------------------

/// 页面完整的 HTML / CSS / JS 代码快照（供编辑器「页面代码」查看 / 编辑）。
#[derive(Debug, Clone, PartialEq)]
pub struct PageCode {
    pub html: String,
    pub css: String,
    pub js: String,
}

/// 渲染整页 HTML（导出与本地预览使用同一份结果）。
pub fn render_page_html(project: &Project, page: &Page) -> String {
    // 页面代码覆盖：在「页面代码」里保存了完整 HTML 时直接原样输出
    if !page.custom_html.trim().is_empty() {
        return page.custom_html.clone();
    }
    let settings = &project.settings;
    let theme = ResolvedTheme::from_settings(settings);

    let mut site_title = if settings.site_title.trim().is_empty() {
        project.name.trim().to_string()
    } else {
        settings.site_title.trim().to_string()
    };
    if site_title.is_empty() {
        site_title = "我的小站".to_string();
    }
    let page_title = if page.title.trim().is_empty() {
        site_title.clone()
    } else {
        page.title.trim().to_string()
    };
    let doc_title = if page.is_home || page_title == site_title {
        site_title.clone()
    } else {
        format!("{page_title} · {site_title}")
    };

    let decorations = match settings.decorations.as_str() {
        "stars" => "stars",
        "none" => "none",
        _ => "petals",
    };
    let mode_class = if theme.mode == "dark" {
        "mode-dark"
    } else {
        "mode-light"
    };
    let home_file = home_page(project)
        .map(page_file_name)
        .unwrap_or_else(|| "index.html".to_string());

    let custom_css = settings.custom_css.trim();
    let custom_js = settings.custom_js.trim();
    let page_css_override = page.custom_css.trim();
    let page_js_override = page.custom_js.trim();

    // 空白模板的初始状态（整个项目只有一个页面且没有任何区块）：
    // 直接输出一张纯白页面 —— 没有页头、页脚、装饰、光斑和占位文字。
    // 只要用户添加了第一个区块（或新建了其它页面），就会走下面的完整渲染流程。
    if project.pages.len() == 1 && page.blocks.is_empty() {
        let mut html = String::with_capacity(512);
        html.push_str("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n");
        html.push_str("<meta charset=\"utf-8\">\n");
        html.push_str("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        let _ = writeln!(html, "<title>{}</title>", html_escape(&doc_title));
        html.push_str("<link rel=\"icon\" type=\"image/svg+xml\" href=\"favicon.svg\">\n");
        // 空白页只保留极简复位样式，不加载完整的 style.css / site.js，
        // 这样「页面代码」里看到的也是真正精简的空白页代码。
        html.push_str("<style id=\"page-base-style\">html,body{margin:0;padding:0;background:#ffffff;min-height:100%;}</style>\n");
        if !custom_css.is_empty() {
            let _ = writeln!(html, "<style id=\"custom-css\">\n{custom_css}\n</style>");
        }
        if !page_css_override.is_empty() {
            let _ = writeln!(html, "<style id=\"page-css\">\n{page_css_override}\n</style>");
        }
        html.push_str("</head>\n<body class=\"page-blank\">\n");
        if !custom_js.is_empty() {
            let safe_js = custom_js.replace("</script", "<\\/script");
            let _ = writeln!(html, "<script id=\"custom-js\">\n{safe_js}\n</script>");
        }
        if !page_js_override.is_empty() {
            let safe_js = page_js_override.replace("</script", "<\\/script");
            let _ = writeln!(html, "<script id=\"page-js\">\n{safe_js}\n</script>");
        }
        html.push_str("</body>\n</html>\n");
        return html;
    }

    let mut html = String::with_capacity(4096);
    html.push_str("<!DOCTYPE html>\n<html lang=\"zh-CN\">\n<head>\n");
    html.push_str("<meta charset=\"utf-8\">\n");
    html.push_str("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
    let _ = writeln!(html, "<title>{}</title>", html_escape(&doc_title));

    let description = settings.site_description.trim();
    if !description.is_empty() {
        let _ = writeln!(
            html,
            "<meta name=\"description\" content=\"{}\">",
            html_escape(description)
        );
        let _ = writeln!(
            html,
            "<meta property=\"og:description\" content=\"{}\">",
            html_escape(description)
        );
    }
    let _ = writeln!(
        html,
        "<meta name=\"theme-color\" content=\"{}\">",
        html_escape(&theme.primary)
    );
    let _ = writeln!(
        html,
        "<meta property=\"og:title\" content=\"{}\">",
        html_escape(&doc_title)
    );
    html.push_str("<meta property=\"og:type\" content=\"website\">\n");
    html.push_str("<link rel=\"icon\" type=\"image/svg+xml\" href=\"favicon.svg\">\n");
    // 公共样式自动引入；站点自定义 CSS 在后，页面专属 CSS 最后（追加覆盖，不替换公共样式）
    html.push_str("<link rel=\"stylesheet\" href=\"style.css\">\n");
    if !custom_css.is_empty() {
        let _ = writeln!(html, "<style id=\"custom-css\">\n{custom_css}\n</style>");
    }
    if !page_css_override.is_empty() {
        let _ = writeln!(html, "<style id=\"page-css\">\n{page_css_override}\n</style>");
    }
    html.push_str(&global_config_script(project));
    html.push_str("<script src=\"site.js\" defer></script>\n");
    html.push_str("</head>\n");
    let _ = writeln!(
        html,
        "<body class=\"{mode_class} fx-{decorations}\">"
    );

    // 背景光斑 + 动效层（装饰动效选「无动效」时不渲染，保持干净背景）
    if decorations != "none" {
        html.push_str("<div class=\"bg-deco\" aria-hidden=\"true\"><span class=\"glow glow-a\"></span><span class=\"glow glow-b\"></span><span class=\"glow glow-c\"></span></div>\n");
        let _ = writeln!(
            html,
            "<div id=\"fx-layer\" class=\"fx-layer\" data-fx=\"{decorations}\" aria-hidden=\"true\"></div>"
        );
    }

    // 顶部导航（可在站点设置中关闭 showHeader）
    if settings.show_header {
        html.push_str("<header class=\"site-header\">\n  <div class=\"site-header-inner\">\n");
        let _ = write!(
            html,
            "    <a class=\"site-brand\" href=\"{}\"><span class=\"brand-mark\" aria-hidden=\"true\">✦</span><span class=\"brand-name\">{}</span></a>\n",
            html_escape(&home_file),
            html_escape(&site_title)
        );
        if project.pages.len() > 1 {
            html.push_str("    <nav class=\"site-nav\" aria-label=\"页面导航\">");
            for p in &project.pages {
                let file = page_file_name(p);
                let title = if p.title.trim().is_empty() {
                    "未命名页面"
                } else {
                    p.title.trim()
                };
                if p.id == page.id {
                    let _ = write!(
                        html,
                        "<a class=\"nav-link is-active\" href=\"{}\" aria-current=\"page\">{}</a>",
                        html_escape(&file),
                        html_escape(title)
                    );
                } else {
                    let _ = write!(
                        html,
                        "<a class=\"nav-link\" href=\"{}\">{}</a>",
                        html_escape(&file),
                        html_escape(title)
                    );
                }
            }
            html.push_str("</nav>\n");
        }
        html.push_str("  </div>\n</header>\n");
    }

    // 主体区块
    html.push_str("<main class=\"site-main\">\n  <div class=\"container\">\n");
    if page.blocks.is_empty() {
        html.push_str("    <div class=\"empty-page\">✨ 这里还没有内容</div>\n");
    } else {
        for block in &page.blocks {
            html.push_str("    ");
            html.push_str(&render_block(block, project));
            html.push('\n');
        }
    }
    html.push_str("  </div>\n</main>\n");

    // 页脚（可在站点设置中关闭 showFooter）
    if settings.show_footer {
        let year = chrono::Utc::now().format("%Y").to_string();
        let footer_raw = if settings.footer_text.trim().is_empty() {
            DEFAULT_FOOTER_TEXT
        } else {
            settings.footer_text.trim()
        };
        let footer = html_escape(footer_raw)
            .replace("{year}", &year)
            .replace("{siteTitle}", &html_escape(&site_title));
        let _ = writeln!(
            html,
            "<footer class=\"site-footer\"><p>{footer}</p></footer>"
        );
    }

    // 自定义 JS：站点自定义 JS 先执行，页面专属 JS 追加在后（不替换公共 site.js）
    if !custom_js.is_empty() {
        let safe_js = custom_js.replace("</script", "<\\/script");
        let _ = writeln!(html, "<script id=\"custom-js\">\n{safe_js}\n</script>");
    }
    if !page_js_override.is_empty() {
        let safe_js = page_js_override.replace("</script", "<\\/script");
        let _ = writeln!(html, "<script id=\"page-js\">\n{safe_js}\n</script>");
    }

    html.push_str("</body>\n</html>\n");
    html
}

/// 渲染页面主体区块的 HTML（不含页头 / 页脚 / 外层文档，供 Jinja2 模板复用）。
pub fn render_blocks_html(project: &Project, page: &Page) -> String {
    let mut out = String::new();
    for block in &page.blocks {
        out.push_str("    ");
        out.push_str(&render_block(block, project));
        out.push('\n');
    }
    if out.is_empty() && !(project.pages.len() == 1 && page.blocks.is_empty()) {
        out.push_str("    <div class=\"empty-page\">✨ 这里还没有内容</div>\n");
    }
    out
}

/// 页面代码快照（在编辑器的「页面代码」标签页里查看与编辑）。
/// 返回当前页面的**前端实时代码**（公共样式 / 脚本只包含当前页面组件需要的内容）：
/// - `html`：完整页面 HTML（含公共样式 / 脚本引用、站点与页面自定义代码、全部组件）
/// - `css`：CSS = 当前页面用到的公共样式 + 站点自定义 CSS + 本页专属 CSS（用 @moesite 标记分区）
/// - `js`：JS = 当前页面用到的公共 site.js + 站点自定义 JS + 本页专属 JS（用 @moesite 标记分区）
///
/// 页面包含自定义 HTML / 任意 HTML 区块 / 改写过的区块内部 HTML 时，公共部分回退为完整文件。
pub fn render_page_code(project: &Project, page: &Page) -> PageCode {
    let html = render_page_html(project, page);
    let blank_page = project.pages.len() == 1 && page.blocks.is_empty();
    let base_css = if blank_page {
        "html,body{margin:0;padding:0;background:#ffffff;min-height:100%;}".to_string()
    } else {
        render_page_common_css(project, page)
    };
    let base_js = if blank_page {
        String::new()
    } else {
        render_page_common_js(project, page)
    };
    let css = format!(
        "/* @moesite:common:css */\n{}\n\n/* @moesite:site:css */\n{}\n\n/* @moesite:page:css */\n{}\n",
        base_css.trim(),
        project.settings.custom_css.trim(),
        page.custom_css.trim()
    );
    let js = format!(
        "/* @moesite:common:js */\n{}\n\n/* @moesite:site:js */\n{}\n\n/* @moesite:page:js */\n{}\n",
        base_js.trim(),
        project.settings.custom_js.trim(),
        page.custom_js.trim()
    );
    PageCode { html, css, js }
}

/// 页面使用了整页自定义 HTML、任意 HTML 区块或手动改写区块内部 HTML 时，
/// 无法判断具体用到哪些公共样式与脚本，直接输出完整公共资源（与预览 / 导出一致）。
fn page_uses_custom_markup(page: &Page) -> bool {
    !page.custom_html.trim().is_empty()
        || page.blocks.iter().any(|b| {
            b.block_type == "html" || !b.prop_str_or("rawInnerHtml", "").trim().is_empty()
        })
}

fn page_has_block(page: &Page, block_type: &str) -> bool {
    page.blocks.iter().any(|b| b.block_type == block_type)
}

fn page_has_interactions(page: &Page) -> bool {
    page
        .blocks
        .iter()
        .any(|b| !b.prop_str_or("interactionJs", "").trim().is_empty())
}

/// 按钮是否用到了站点脚本里的可视化点击逻辑 / 点击动画 / 本体运动。
fn button_needs_script(block: &Block) -> bool {
    if block.block_type != "button" {
        return false;
    }
    if !block.prop_str_or("js", "").trim().is_empty() {
        return false;
    }
    let action = block.prop_str_or("action", "none");
    let action = action.trim();
    let anim = block.prop_str_or("anim", "none");
    let anim = anim.trim();
    (BUTTON_ACTIONS.contains(&action) && action != "none")
        || (BUTTON_ANIMS.contains(&anim) && anim != "none")
        || block.prop_bool_or("motionColor", false)
        || block.prop_bool_or("motionSize", false)
        || block.prop_bool_or("motionPos", false)
}

fn page_effect_kinds(page: &Page) -> Vec<String> {
    page.blocks
        .iter()
        .filter(|b| b.block_type == "effect")
        .map(|b| b.prop_str_or("effect", "typewriter").trim().to_string())
        .collect()
}

/// 页面里是否有带 `.reveal` 入场类名的区块（普通组件 / 文字特效 / 关闭全屏的粒子特效）。
fn page_blocks_reveal(page: &Page) -> bool {
    page.blocks.iter().any(|b| {
        if b.block_type != "effect" {
            return true;
        }
        let kind = b.prop_str_or("effect", "typewriter");
        let kind = kind.trim();
        if matches!(kind, "typewriter" | "gradienttext") {
            return true;
        }
        matches!(kind, "petals" | "stars" | "custom") && !effect_fx_bg(b, kind)
    })
}

/// 从完整公共样式里截取 [start, end) 片段；end 为空表示截到文件末尾。
fn css_region<'a>(css: &'a str, start: &str, end: &str) -> &'a str {
    let Some(i) = css.find(start) else {
        return "";
    };
    let rest = &css[i..];
    if end.is_empty() {
        return rest;
    }
    match rest.find(end) {
        Some(j) if j > 0 => &rest[..j],
        _ => rest,
    }
}

/// 按当前页面实际用到的组件裁剪公共 CSS（只保留主题基础样式 + 当前页面组件 / 特效需要的部分）。
fn render_page_common_css(project: &Project, page: &Page) -> String {
    let full = render_css(project);
    if page_uses_custom_markup(page) {
        return full;
    }
    let settings = &project.settings;
    let has_deco = settings.decorations.as_str() != "none";
    let effects = page_effect_kinds(page);
    let any_effect = !effects.is_empty();
    let any_text_effect = page.blocks.iter().any(|b| !text_effect_of(b).is_empty());
    let interactions = page_has_interactions(page);
    let button_fx = interactions || page.blocks.iter().any(button_needs_script);
    let custom_fx = interactions || effects.iter().any(|k| k == "custom");
    // 「装饰动效」选「无动效」时入场动画整体关闭（body.fx-none），不需要 reveal 样式
    let needs_reveal = has_deco && page_blocks_reveal(page);

    let mut out = String::new();
    // 主题变量与全局基础样式（任何页面都需要）
    let head_end = full.find("/* —— 背景光斑 —— */").unwrap_or(full.len());
    out.push_str(&full[..head_end]);

    let mut add = |piece: &str| {
        let piece = piece.trim();
        if piece.is_empty() {
            return;
        }
        if !out.ends_with('\n') {
            out.push('\n');
        }
        out.push_str(piece);
        out.push_str("\n\n");
    };

    if has_deco {
        add(css_region(
            &full,
            "/* —— 背景光斑 —— */",
            "/* —— 飘落花瓣 / 星光 装饰层 —— */",
        ));
        add(css_region(
            &full,
            "/* —— 飘落花瓣 / 星光 装饰层 —— */",
            "/* —— 顶部导航 —— */",
        ));
    }
    if settings.show_header {
        add(css_region(&full, "/* —— 顶部导航 —— */", "/* —— 主体容器 —— */"));
    }
    add(css_region(&full, "/* —— 主体容器 —— */", "/* —— 入场动画"));
    if needs_reveal {
        add(css_region(&full, "/* —— 入场动画", "/* —— 自定义 HTML 区块"));
    }
    add(css_region(&full, "/* —— 对齐工具类 —— */", "/* —— 标题 —— */"));

    // 组件样式：只输出当前页面里出现的组件
    let block_regions: [(&str, &str, &str); 14] = [
        ("heading", "/* —— 标题 —— */", "/* —— 段落 —— */"),
        ("paragraph", "/* —— 段落 —— */", "/* —— 图片 —— */"),
        ("image", "/* —— 图片 —— */", "/* —— 按钮 —— */"),
        ("button", "/* —— 按钮 —— */", "/* —— 卡片 —— */"),
        ("card", "/* —— 卡片 —— */", "/* —— 组件预设主题 —— */"),
        ("divider", "/* —— 分隔线 —— */", "/* —— 页脚 —— */"),
        (
            "list",
            "/* ===== 扩展区块：列表 / 引用 / 代码块 / 视频 / 链接组 / 相册 / 间距 ===== */",
            "/* —— 引用 —— */",
        ),
        ("quote", "/* —— 引用 —— */", "/* —— 代码块 —— */"),
        ("code", "/* —— 代码块 —— */", "/* —— 视频 —— */"),
        ("video", "/* —— 视频 —— */", "/* —— 链接组 —— */"),
        ("links", "/* —— 链接组 —— */", "/* —— 相册 —— */"),
        ("gallery", "/* —— 相册 —— */", "/* —— 间距 —— */"),
        ("spacer", "/* —— 间距 —— */", "/* —— 纯色背景区块 —— */"),
        (
            "colorblock",
            "/* —— 纯色背景区块 —— */",
            "/* —— 效果库区块 —— */",
        ),
    ];
    for (kind, start, end) in block_regions {
        if page_has_block(page, kind) {
            add(css_region(&full, start, end));
        }
    }

    // 组件预设主题样式：页面里出现按钮 / 卡片 / 链接组时输出（现代 = 默认样式，其余为附加类名覆盖）
    if page_has_block(page, "button") || page_has_block(page, "card") || page_has_block(page, "links") {
        add(css_region(&full, "/* —— 组件预设主题 —— */", "/* —— 分隔线 —— */"));
    }

    if settings.show_footer {
        add(css_region(&full, "/* —— 页脚 —— */", "/* —— 空页面占位 —— */"));
    }
    if page.blocks.is_empty() {
        add(css_region(&full, "/* —— 空页面占位 —— */", "/* —— 响应式 —— */"));
    }
    add(css_region(&full, "/* —— 响应式 —— */", "/* ===== 扩展区块"));

    if any_effect || any_text_effect || interactions {
        add(css_region(&full, "/* —— 效果库区块 —— */", "/* —— 组件文字特效"));
        add(css_region(&full, "/* —— 组件文字特效", "/* —— 按钮交互"));
    }
    if button_fx {
        add(css_region(&full, "/* —— 按钮交互", "/* —— 无障碍"));
    }
    add(css_region(&full, "/* —— 无障碍", "/* —— 组件专属可视化交互"));
    if interactions {
        add(css_region(&full, "/* —— 组件专属可视化交互", "/* —— 自定义特效区块"));
    }
    if custom_fx {
        add(css_region(&full, "/* —— 自定义特效区块", ""));
    }
    // 运行时外观与交互（个性化设置抽屉 / 站内搜索 / 深色切换 / 动态背景 / 点击涟漪 / 入场动画）
    if runtime_enabled(&project.settings) {
        add(css_region(&full, "/* —— 运行时外观与交互 —— */", "/* —— 自定义特效区块"));
    }
    out.trim_end().to_string() + "\n"
}

/// 从 site.js 中按 `@moesite:part` 标记截取一个功能片段。
fn js_part(js: &str, name: &str) -> String {
    let start = format!("/* @moesite:part:{name}:start */");
    let end = format!("/* @moesite:part:{name}:end */");
    let Some(i) = js.find(&start) else {
        return String::new();
    };
    let after = i + start.len();
    let Some(j) = js[after..].find(&end) else {
        return String::new();
    };
    js[after..after + j]
        .trim_matches(|c: char| c == '\n' || c == '\r')
        .to_string()
}

/// 按当前页面实际用到的功能裁剪公共 JS（site.js）。
fn render_page_common_js(project: &Project, page: &Page) -> String {
    let js = render_site_js();
    if page_uses_custom_markup(page) {
        return js.to_string();
    }
    let Some(first_marker) = js.find("/* @moesite:part:") else {
        return js.to_string();
    };
    let has_deco = project.settings.decorations.as_str() != "none";
    let effects = page_effect_kinds(page);
    let any_effect = !effects.is_empty();
    let any_text_effect = page.blocks.iter().any(|b| !text_effect_of(b).is_empty());
    let has_effects = any_effect || any_text_effect;
    let interactions = page_has_interactions(page);
    let button_fx = interactions || page.blocks.iter().any(button_needs_script);
    let custom_fx = interactions || effects.iter().any(|k| k == "custom");
    let runtime = custom_fx || button_fx || interactions;
    // 入场动画只在开启「装饰动效」时生效；无动效时页面是纯静态的，不需要 reveal 脚本
    let needs_reveal = has_deco && page_blocks_reveal(page);
    let has_runtime_ui = runtime_enabled(&project.settings);
    let has_backend_bridge = project.settings.backend.enabled;
    // 页面没有任何需要脚本的功能（无装饰动效 / 无特效 / 无按钮交互 / 无积木交互 / 无运行时外观 / 无后端桥接）时输出空 JS
    if !(has_deco || has_effects || button_fx || interactions || has_runtime_ui || has_backend_bridge) {
        return String::new();
    }

    let mut out = String::new();
    out.push_str(js[..first_marker].trim_end());
    out.push_str("\n\n");
    let mut add = |name: &str| {
        let part = js_part(js, name);
        if !part.is_empty() {
            out.push_str(&part);
            out.push_str("\n\n");
        }
    };
    if has_deco || any_effect {
        add("fx-particles");
    }
    if has_deco {
        add("fx-deco");
    }
    if has_effects {
        add("fx-setup");
    }
    if runtime {
        add("fx-runtime");
    }
    if interactions {
        add("fx-interactions");
    }
    if has_runtime_ui {
        add("fx-runtime-ui");
    }
    if has_backend_bridge {
        add("fx-backend");
    }
    if needs_reveal {
        add("fx-reveal");
    }
    add("fx-scroll");
    if button_fx {
        add("fx-buttons");
    }
    add("fx-core-tail");
    out.push_str("  /* @moesite:init:start */\n");
    out.push_str("  safe(restoreScroll);\n");
    if has_deco {
        out.push_str("  safe(buildFx);\n");
    }
    if has_effects {
        out.push_str("  safe(setupEffects);\n");
    }
    if button_fx {
        out.push_str("  safe(setupButtonEffects);\n");
    }
    if interactions {
        out.push_str("  safe(setupBlockInteractions);\n");
    }
    if has_runtime_ui {
        out.push_str("  safe(setupRuntimeUI);\n");
    }
    if has_backend_bridge {
        out.push_str("  safe(setupBackendBridge);\n");
    }
    if needs_reveal {
        out.push_str("  safe(setupReveal);\n");
    }
    out.push_str("  safe(trackScroll);\n");
    out.push_str("  safe(setupLinkGuard);\n");
    out.push_str("  /* @moesite:init:end */\n})();\n");
    out
}

// ---------------------------------------------------------------------------
// 区块渲染
// ---------------------------------------------------------------------------

fn align_class(block: &Block, default: &str) -> &'static str {
    match block.prop_str_or("align", default).as_str() {
        "center" => "align-center",
        "right" => "align-right",
        _ => "align-left",
    }
}

/// 「不对齐（自由位置）」的位移样式：用 translate 平移区块，不影响其它区块排版。
fn free_move_style(block: &Block) -> String {
    if block.prop_str_or("align", "") != "free" {
        return String::new();
    }
    let x = prop_int(block, "freeX").unwrap_or(0).clamp(-2000, 2000);
    let y = prop_int(block, "freeY").unwrap_or(0).clamp(-2000, 2000);
    format!("transform:translate({x}px,{y}px);position:relative;z-index:2;")
}

/// 文字样式属性（颜色 + 字号）：仅返回实际设置的声明，保持无设置时 HTML 不变。
fn text_style_attr(block: &Block) -> String {
    let mut css = String::new();
    if let Some(c) = inline_color(&block.prop_str_or("color", "")) {
        css.push_str(&format!("color:{c}"));
    }
    if let Some(v) = prop_int(block, "fontSize") {
        if (8..=96).contains(&v) {
            if !css.is_empty() {
                css.push(';');
            }
            css.push_str(&format!("font-size:{v}px"));
        }
    }
    if css.is_empty() {
        String::new()
    } else {
        format!(" style=\"{}\"", html_escape(&css))
    }
}

/// 区块自定义颜色：空或无效时返回 None（使用主题颜色）。
fn inline_color(value: &str) -> Option<String> {
    let v = value.trim();
    if v.is_empty() {
        return None;
    }
    normalize_hex(v)
}

/// 渲染单个区块：返回 `<section class="block ..." data-block-id="...">`。
///
/// - 每个区块都带 `data-block-id`，供编辑器预览做单击选中 / 内联编辑 / 双击打开详细设置
/// - 所有区块都支持通用的 `customClass` / `customStyle` 扩展（高自由度）
/// - `html` 区块的内容**原样输出**，不进行转义
pub fn render_block(block: &Block, project: &Project) -> String {
    let id = block.id.trim();
    let mut attrs = String::new();
    if !id.is_empty() {
        attrs.push_str(&format!(" data-block-id=\"{}\"", html_escape(id)));
    }

    let (type_classes, mut inner): (String, String) = match block.block_type.as_str() {
        "heading" => {
            // 标题区块支持自定义锚点，供 `#锚点` 链接跳转
            let anchor = block.prop_str_or("anchor", "");
            if validate::is_valid_anchor(anchor.trim()) {
                attrs.push_str(&format!(" id=\"{}\"", html_escape(anchor.trim())));
            }
            render_heading_inner(block)
        }
        "paragraph" => render_paragraph_inner(block),
        "image" => render_image_inner(block),
        "button" => render_button_inner(block, project),
        "card" => render_card_inner(block, project),
        "divider" => render_divider_inner(block),
        "list" => render_list_inner(block),
        "quote" => render_quote_inner(block),
        "code" => render_code_inner(block),
        "video" => render_video_inner(block),
        "links" => render_links_inner(block, project),
        "gallery" => render_gallery_inner(block),
        "spacer" => render_spacer_inner(block),
        "colorblock" => render_colorblock_inner(block),
        "effect" => render_effect_inner(block),
        "html" => ("block-html reveal".to_string(), block.prop_str_or("html", "")),
        other => {
            return format!("<!-- 未知区块类型：{} -->", html_escape(other));
        }
    };

    // 页面代码（HTML）里直接修改某个组件内部代码时，原样保留用户编辑的内部 HTML
    let raw_inner = block.prop_str_or("rawInnerHtml", "");
    if !raw_inner.trim().is_empty() {
        inner = raw_inner;
    }

    let mut classes = format!("block {type_classes}");
    let custom_class = block.prop_str_or("customClass", "");
    let custom_class = custom_class.trim();
    if !custom_class.is_empty() {
        classes.push(' ');
        classes.push_str(custom_class);
    }
    let custom_style = block.prop_str_or("customStyle", "");
    let custom_style = custom_style.trim();
    // 按钮区块：外观与自定义 CSS 都直接作用于按钮本身（不再套在外围 section 上）
    let combined_style = if block.block_type == "button" {
        let mut s = spacing_style(block);
        s.push_str(&free_move_style(block));
        s
    } else {
        // 通用「外观自由度」属性（背景 / 圆角 / 内外边距 / 最大宽度 / 阴影 / 边框）+ 自定义内联样式
        let mut s = box_style(block);
        if !custom_style.is_empty() {
            s.push_str(custom_style);
        }
        s
    };
    let style_attr = if combined_style.is_empty() {
        String::new()
    } else {
        format!(" style=\"{}\"", html_escape(&combined_style))
    };
    let mut extra_attrs = format!(" data-block-type=\"{}\"", html_escape(&block.block_type));
    if block.block_type == "effect" {
        // 供编辑器预览在悬停虚线框时显示具体特效名称
        extra_attrs.push_str(&format!(
            " data-fx-name=\"{}\"",
            html_escape(&effect_display_name(block))
        ));
    }
    if block.prop_str_or("align", "") == "free" {
        extra_attrs.push_str(" data-free=\"1\"");
    }
    // 组件积木逻辑（WPF 积木编辑器编译生成的 JS）：由 site.js 按触发方式执行
    let interaction_js = block.prop_str_or("interactionJs", "");
    let interaction_js = interaction_js.trim();
    if !interaction_js.is_empty() {
        let on = match block.prop_str_or("interactionTrigger", "click").as_str() {
            "load" => "load",
            "visible" => "visible",
            _ => "click",
        };
        extra_attrs.push_str(&format!(
            " data-interaction=\"{}\" data-interaction-on=\"{}\"",
            html_escape(interaction_js),
            on
        ));
    }
    format!(
        "<section class=\"{}\"{attrs}{style_attr}{extra_attrs}>{inner}</section>",
        html_escape(&classes)
    )
}

/// 上下外边距（供按钮区块使用：按钮自身承载外观样式，section 只负责间距与自由位移）。
fn spacing_style(block: &Block) -> String {
    let mut css = String::new();
    if let Some(v) = prop_int(block, "boxMarginTop") {
        if (0..=240).contains(&v) {
            let _ = write!(css, "margin-top:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMarginBottom") {
        if (0..=240).contains(&v) {
            let _ = write!(css, "margin-bottom:{v}px;");
        }
    }
    css
}

/// 读取整数属性（兼容数字与字符串写法）。
fn prop_int(block: &Block, key: &str) -> Option<i64> {
    match block.prop(key) {
        Some(Value::Number(n)) => n.as_i64().or_else(|| n.as_f64().map(|f| f as i64)),
        Some(Value::String(s)) => s.trim().parse::<i64>().ok(),
        _ => None,
    }
}

/// 过滤 CSS 值里的危险字符（只用于内联样式属性，避免破坏 HTML 结构）。
fn css_safe(value: &str) -> Option<String> {
    let v = value.trim();
    if v.is_empty()
        || v.contains('<')
        || v.contains('>')
        || v.contains('"')
        || v.contains('{')
        || v.contains('}')
        || v.contains(';')
    {
        return None;
    }
    Some(v.to_string())
}

/// 通用「外观自由度」样式：所有区块都可以设置背景、圆角、内边距、上下外边距、最大宽度、阴影、边框。
fn box_style(block: &Block) -> String {
    let mut css = String::new();
    if let Some(bg) = css_safe(&block.prop_str_or("boxBg", "")) {
        let _ = write!(css, "background:{bg};");
    }
    if let Some(v) = prop_int(block, "boxPadding") {
        if (0..=160).contains(&v) {
            let _ = write!(css, "padding:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxRadius") {
        if (0..=96).contains(&v) {
            let _ = write!(css, "border-radius:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMarginTop") {
        if (0..=240).contains(&v) {
            let _ = write!(css, "margin-top:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMarginBottom") {
        if (0..=240).contains(&v) {
            let _ = write!(css, "margin-bottom:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMaxWidth") {
        if (200..=1600).contains(&v) {
            // 注意：body 是 column flex 容器，只写 max-width + auto margin 会让区块按内容宽度收缩，
            // 加上 width:100% 才能让经过缩放的区块宽度精确等于 max-width（与预览拖动缩放手柄所见一致）。
            let _ = write!(
                css,
                "width:100%;max-width:{v}px;margin-left:auto;margin-right:auto;"
            );
        }
    }
    if let Some(v) = prop_int(block, "boxMinHeight") {
        if (1..=2000).contains(&v) {
            let _ = write!(css, "min-height:{v}px;");
        }
    }
    if block.prop_bool_or("boxShadow", false) {
        css.push_str("box-shadow:0 12px 32px rgba(20,40,60,.16);");
    }
    if let Some(border) = css_safe(&block.prop_str_or("boxBorder", "")) {
        let _ = write!(css, "border:{border};");
    }
    css.push_str(&free_move_style(block));
    css
}

/// 按钮区块的直接样式：背景、内边距、圆角、边框、阴影、宽高、文字颜色 / 字号、自定义样式都写在按钮 `<a>` 上。
fn button_style(block: &Block) -> String {
    let mut css = String::new();
    if let Some(bg) = css_safe(&block.prop_str_or("boxBg", "")) {
        let _ = write!(css, "background:{bg};");
    }
    if let Some(v) = prop_int(block, "boxPadding") {
        if (0..=120).contains(&v) {
            let _ = write!(css, "padding:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxRadius") {
        if (0..=96).contains(&v) {
            let _ = write!(css, "border-radius:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMaxWidth") {
        if (200..=1600).contains(&v) {
            let _ = write!(css, "max-width:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "boxMinHeight") {
        if (1..=600).contains(&v) {
            let _ = write!(css, "min-height:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "btnWidth") {
        if (40..=1200).contains(&v) {
            let _ = write!(css, "width:{v}px;");
        }
    }
    if let Some(v) = prop_int(block, "btnHeight") {
        if (24..=400).contains(&v) {
            let _ = write!(css, "height:{v}px;");
        }
    }
    if block.prop_bool_or("boxShadow", false) {
        css.push_str("box-shadow:0 12px 32px rgba(20,40,60,.16);");
    }
    if let Some(border) = css_safe(&block.prop_str_or("boxBorder", "")) {
        let _ = write!(css, "border:{border};");
    }
    if let Some(c) = inline_color(&block.prop_str_or("color", "")) {
        let _ = write!(css, "color:{c};");
    }
    if let Some(v) = prop_int(block, "fontSize") {
        if (8..=96).contains(&v) {
            let _ = write!(css, "font-size:{v}px;");
        }
    }
    let custom = block.prop_str_or("customStyle", "");
    let custom = custom.trim();
    if !custom.is_empty() {
        css.push_str(custom);
    }
    css
}

/// 组件预设主题（按钮 / 卡片 / 链接组）：modern / metro / aero / luna / classic / liquidglass。
/// 未知值一律回退为「现代化」（默认样式，不添加附加类名）。
fn normalize_ui_theme(raw: &str) -> &'static str {
    match raw.trim() {
        "metro" => "metro",
        "aero" => "aero",
        "luna" => "luna",
        "classic" => "classic",
        "liquidglass" => "liquidglass",
        _ => "modern",
    }
}

/// 解析某个区块最终生效的预设主题：区块自己的 uiTheme 为空 / site / inherit 时跟随站点设置的 componentTheme。
fn ui_theme_of(block: &Block, project: &Project) -> &'static str {
    let own = block.prop_str_or("uiTheme", "");
    let own = own.trim();
    if !own.is_empty() && !matches!(own, "site" | "inherit" | "default") {
        return normalize_ui_theme(own);
    }
    normalize_ui_theme(&project.settings.component_theme)
}

/// 预设主题类名：现代化保持默认样式与原有输出，不添加额外类名。
fn ui_theme_class(theme: &str) -> String {
    if theme == "modern" {
        String::new()
    } else {
        format!(" preset-{theme}")
    }
}

/// 组件上应用的文字特效（typewriter / gradienttext）；空字符串表示没有。
fn text_effect_of(block: &Block) -> &'static str {
    let raw = block.prop_str_or("textEffect", "");
    match raw.trim() {
        "typewriter" => "typewriter",
        "gradienttext" => "gradienttext",
        _ => "",
    }
}

fn render_heading_inner(block: &Block) -> (String, String) {
    let level = match block.prop_i64_or("level", 2) {
        1 => 1,
        3 => 3,
        _ => 2,
    };
    let align = align_class(block, "left");
    let text = html_escape(&block.prop_str_or("text", ""));
    let style = text_style_attr(block);
    let inner = match text_effect_of(block) {
        "typewriter" => format!(
            "<h{level} class=\"heading fx-typewriter-el\" data-fx-effect=\"typewriter\"{style}><span class=\"fx-type-text\">{text}</span></h{level}>"
        ),
        "gradienttext" => format!(
            "<h{level} class=\"heading fx-text-gradient\" data-fx-effect=\"gradienttext\"{style}>{text}</h{level}>"
        ),
        _ => format!("<h{level} class=\"heading\"{style}>{text}</h{level}>"),
    };
    (format!("block-heading {align} reveal"), inner)
}

fn render_paragraph_inner(block: &Block) -> (String, String) {
    let align = align_class(block, "left");
    let size = match block.prop_str_or("size", "md").as_str() {
        "sm" => "sm",
        "lg" => "lg",
        _ => "md",
    };
    let text = html_escape(&block.prop_str_or("text", ""));
    let style = text_style_attr(block);
    let inner = match text_effect_of(block) {
        "typewriter" => format!(
            "<p class=\"paragraph paragraph-{size} fx-typewriter-el\" data-fx-effect=\"typewriter\"{style}><span class=\"fx-type-text\">{text}</span></p>"
        ),
        "gradienttext" => format!(
            "<p class=\"paragraph paragraph-{size} fx-text-gradient\" data-fx-effect=\"gradienttext\"{style}>{text}</p>"
        ),
        _ => format!("<p class=\"paragraph paragraph-{size}\"{style}>{text}</p>"),
    };
    (format!("block-paragraph {align} reveal"), inner)
}

fn render_image_inner(block: &Block) -> (String, String) {
    let align = align_class(block, "center");
    let width = match block.prop_str_or("width", "wide").as_str() {
        "full" => "full",
        "medium" => "medium",
        "small" => "small",
        _ => "wide",
    };
    let radius = block.prop_i64_or("radius", 18).clamp(0, 64);
    let caption = block.prop_str_or("caption", "");
    let caption_html = if caption.trim().is_empty() {
        String::new()
    } else {
        format!(
            "<figcaption class=\"image-caption\">{}</figcaption>",
            html_escape(caption.trim())
        )
    };

    let classes = format!("block-image {align} reveal");
    let src = resolve_media_src(&block.prop_str_or("src", ""));
    if src.is_empty() {
        return (
            classes,
            format!(
                "<figure class=\"image-figure image-empty\"><div class=\"image-placeholder\"><span>✦</span><p>图片待添加</p></div>{caption_html}</figure>"
            ),
        );
    }

    let alt = html_escape(&block.prop_str_or("alt", ""));
    let align_extra = match align {
        "align-left" => " align-left",
        "align-right" => " align-right",
        _ => "",
    };
    (
        classes,
        format!(
            "<figure class=\"image-figure width-{width}{align_extra}\"><img src=\"{}\" alt=\"{alt}\" loading=\"lazy\" decoding=\"async\" style=\"border-radius:{radius}px\">{caption_html}</figure>",
            html_escape(&src)
        ),
    )
}

fn render_button_inner(block: &Block, project: &Project) -> (String, String) {
    let align = align_class(block, "left");
    let label = block.prop_str_or("label", "按钮");
    let style = match block.prop_str_or("style", "primary").as_str() {
        "soft" => "soft",
        "ghost" => "ghost",
        _ => "primary",
    };
    let href = resolve_href(&block.prop_str_or("href", ""), project);
    let new_tab = block.prop_bool_or("newTab", false);
    let target = if new_tab && href != "#" {
        " target=\"_blank\" rel=\"noopener noreferrer\""
    } else {
        ""
    };
    // 按钮交互：优先执行「完全自定义 JS」；留空时输出可视化点击逻辑 / 点击动画的数据属性，由站点脚本统一处理
    let js = block.prop_str_or("js", "");
    let js = js.trim();
    let mut behavior_attrs = String::new();
    let onclick_attr = if js.is_empty() {
        let action = block.prop_str_or("action", "none");
        let action = action.trim();
        if BUTTON_ACTIONS.contains(&action) && action != "none" {
            behavior_attrs.push_str(&format!(" data-btn-action=\"{}\"", html_escape(action)));
            let action_text = block.prop_str_or("actionText", "");
            let action_text = action_text.trim();
            if !action_text.is_empty() {
                behavior_attrs.push_str(&format!(
                    " data-btn-action-text=\"{}\"",
                    html_escape(action_text)
                ));
            }
            let action_target = block.prop_str_or("actionTarget", "");
            let action_target = action_target.trim();
            if !action_target.is_empty() {
                behavior_attrs.push_str(&format!(
                    " data-btn-target=\"{}\"",
                    html_escape(action_target)
                ));
            }
        }
        let anim = block.prop_str_or("anim", "none");
        let anim = anim.trim();
        if BUTTON_ANIMS.contains(&anim) && anim != "none" {
            behavior_attrs.push_str(&format!(" data-btn-anim=\"{}\"", html_escape(anim)));
            if let Some(color) = inline_color(&block.prop_str_or("animColor", "")) {
                behavior_attrs.push_str(&format!(
                    " data-btn-anim-color=\"{}\"",
                    html_escape(&color)
                ));
            }
        }
        // 本体运动（颜色 / 大小 / 位置）：可单独或组合勾选，由站点脚本用 Web Animations API 合成播放
        if block.prop_bool_or("motionColor", false) {
            let color = inline_color(&block.prop_str_or("motionColorValue", ""))
                .unwrap_or_else(|| "#ffb703".to_string());
            let ms = prop_int(block, "motionColorMs").unwrap_or(650).clamp(150, 2000);
            behavior_attrs.push_str(&format!(
                " data-motion-color=\"{}\" data-motion-color-ms=\"{}\"",
                html_escape(&color),
                ms
            ));
        }
        if block.prop_bool_or("motionSize", false) {
            let scale = prop_int(block, "motionScale").unwrap_or(118).clamp(105, 160);
            let ms = prop_int(block, "motionSizeMs").unwrap_or(500).clamp(100, 2000);
            behavior_attrs.push_str(&format!(
                " data-motion-scale=\"{}\" data-motion-scale-ms=\"{}\"",
                scale, ms
            ));
        }
        if block.prop_bool_or("motionPos", false) {
            let raw_dir = block.prop_str_or("motionMove", "bounce");
            let dir = match raw_dir.trim() {
                "shake" => "shake",
                "up" => "up",
                "down" => "down",
                "left" => "left",
                "right" => "right",
                _ => "bounce",
            };
            let dist = prop_int(block, "motionDistance").unwrap_or(12).clamp(2, 60);
            let ms = prop_int(block, "motionPosMs").unwrap_or(500).clamp(100, 2000);
            behavior_attrs.push_str(&format!(
                " data-motion-move=\"{}\" data-motion-distance=\"{}\" data-motion-move-ms=\"{}\"",
                dir, dist, ms
            ));
        }
        String::new()
    } else {
        let mut code = js.to_string();
        if href == "#" {
            code.push_str("\n;return false;");
        }
        format!(" onclick=\"{}\"", html_escape(&code))
    };
    let anchor_css = button_style(block);
    let anchor_style = if anchor_css.is_empty() {
        String::new()
    } else {
        format!(" style=\"{}\"", html_escape(&anchor_css))
    };
    let theme_class = ui_theme_class(ui_theme_of(block, project));
    let text_effect = text_effect_of(block);
    let (label_class, label_attr, label_inner) = match text_effect {
        "typewriter" => (
            "btn-label fx-typewriter-el",
            " data-fx-effect=\"typewriter\"",
            format!("<span class=\"fx-type-text\">{}</span>", html_escape(label.trim())),
        ),
        "gradienttext" => (
            "btn-label fx-text-gradient",
            " data-fx-effect=\"gradienttext\"",
            html_escape(label.trim()),
        ),
        _ => ("btn-label", "", html_escape(label.trim())),
    };
    (
        format!("block-button {align} reveal"),
        format!(
            "<a class=\"btn btn-{style}{theme_class}\" href=\"{}\"{target}{behavior_attrs}{onclick_attr}{anchor_style}><span class=\"{label_class}\"{label_attr}>{label_inner}</span><span class=\"btn-arrow\" aria-hidden=\"true\">→</span></a>",
            html_escape(&href),
        ),
    )
}

fn render_card_inner(block: &Block, project: &Project) -> (String, String) {
    let layout = match block.prop_str_or("layout", "vertical").as_str() {
        "horizontal" => "horizontal",
        _ => "vertical",
    };
    let accent = block.prop_bool_or("accent", false);
    let title = block.prop_str_or("title", "");
    let text = block.prop_str_or("text", "");
    let image = resolve_media_src(&block.prop_str_or("image", ""));
    let link_label = block.prop_str_or("linkLabel", "");
    let href_raw = block.prop_str_or("href", "");
    let href = resolve_href(&href_raw, project);

    let mut card = String::new();
    if !image.is_empty() {
        let _ = write!(
            card,
            "<div class=\"card-media\"><img src=\"{}\" alt=\"{}\" loading=\"lazy\" decoding=\"async\"></div>",
            html_escape(&image),
            html_escape(title.trim())
        );
    }
    let ts = text_style_attr(block);
    card.push_str("<div class=\"card-body\">");
    if !title.trim().is_empty() {
        let _ = write!(
            card,
            "<h3 class=\"card-title\"{ts}>{}</h3>",
            html_escape(title.trim())
        );
    }
    if !text.trim().is_empty() {
        let _ = write!(
            card,
            "<p class=\"card-text\"{ts}>{}</p>",
            html_escape(text.trim())
        );
    }
    if !link_label.trim().is_empty() && !href_raw.trim().is_empty() {
        let _ = write!(
            card,
            "<a class=\"card-link\" href=\"{}\"><span class=\"card-link-label\">{}</span><span aria-hidden=\"true\">→</span></a>",
            html_escape(&href),
            html_escape(link_label.trim())
        );
    }
    card.push_str("</div>");

    let accent_class = if accent { " card-accent" } else { "" };
    let theme_class = ui_theme_class(ui_theme_of(block, project));
    let radius_style = prop_int(block, "cardRadius")
        .map(|v| format!(" style=\"border-radius:{}px;\"", v.clamp(0, 96)))
        .unwrap_or_default();
    (
        "block-card reveal".to_string(),
        format!("<article class=\"card card-{layout}{accent_class}{theme_class}\"{radius_style}>{card}</article>"),
    )
}

fn render_divider_inner(block: &Block) -> (String, String) {
    let style = match block.prop_str_or("style", "solid").as_str() {
        "dashed" => "dashed",
        "dotted" => "dotted",
        "gradient" => "gradient",
        _ => "solid",
    };
    let width = match block.prop_str_or("width", "full").as_str() {
        "medium" => "medium",
        "small" => "small",
        _ => "full",
    };
    let color = inline_color(&block.prop_str_or("color", ""));
    let line_style = if style != "gradient" {
        color
            .map(|c| format!(" style=\"border-top-color:{c}\""))
            .unwrap_or_default()
    } else {
        String::new()
    };
    (
        format!("block-divider divider-{style} width-{width} reveal"),
        format!("<span class=\"divider-line\"{line_style}></span>"),
    )
}

// ---------------------------------------------------------------------------
// 扩展区块：列表 / 引用 / 代码块 / 视频 / 链接组 / 相册 / 间距
// ---------------------------------------------------------------------------

fn render_list_inner(block: &Block) -> (String, String) {
    let ordered = block.prop_bool_or("ordered", false);
    let raw = block.prop_str_or("items", "");
    let mut items = String::new();
    for line in raw.lines() {
        let t = line.trim();
        if t.is_empty() {
            continue;
        }
        let _ = write!(items, "<li>{}</li>", html_escape(t));
    }
    if items.is_empty() {
        items.push_str("<li>列表项</li>");
    }
    let align = align_class(block, "left");
    let tag = if ordered { "ol" } else { "ul" };
    let style = text_style_attr(block);
    (
        format!("block-list {align} reveal"),
        format!("<{tag} class=\"md-list\"{style}>{items}</{tag}>"),
    )
}

fn render_quote_inner(block: &Block) -> (String, String) {
    let text = html_escape(&block.prop_str_or("text", ""));
    let cite = block.prop_str_or("cite", "");
    let cite = cite.trim();
    let footer = if cite.is_empty() {
        String::new()
    } else {
        format!(
            "<footer class=\"quote-cite\">— {}</footer>",
            html_escape(cite)
        )
    };
    let style = text_style_attr(block);
    let quote_text = match text_effect_of(block) {
        "typewriter" => format!(
            "<p class=\"quote-text fx-typewriter-el\" data-fx-effect=\"typewriter\"><span class=\"fx-type-text\">{text}</span></p>"
        ),
        "gradienttext" => format!(
            "<p class=\"quote-text fx-text-gradient\" data-fx-effect=\"gradienttext\">{text}</p>"
        ),
        _ => format!("<p class=\"quote-text\">{text}</p>"),
    };
    (
        "block-quote reveal".to_string(),
        format!("<blockquote class=\"quote\"{style}>{quote_text}{footer}</blockquote>"),
    )
}

fn render_code_inner(block: &Block) -> (String, String) {
    let code = html_escape(&block.prop_str_or("code", ""));
    let lang = block.prop_str_or("language", "");
    let lang = lang.trim();
    let lang_attr = if lang.is_empty() {
        String::new()
    } else {
        format!(" data-lang=\"{}\"", html_escape(lang))
    };
    (
        "block-code reveal".to_string(),
        format!("<pre class=\"code-block\"{lang_attr}><code>{code}</code></pre>"),
    )
}

fn render_video_inner(block: &Block) -> (String, String) {
    let caption = block.prop_str_or("caption", "");
    let caption_html = if caption.trim().is_empty() {
        String::new()
    } else {
        format!(
            "<figcaption class=\"video-caption\">{}</figcaption>",
            html_escape(caption.trim())
        )
    };
    let classes = "block-video reveal".to_string();
    let src = resolve_media_src(&block.prop_str_or("src", ""));
    if src.is_empty() {
        return (
            classes,
            format!(
                "<figure class=\"video-figure video-empty\"><div class=\"video-placeholder\"><span>▶</span><p>视频待添加</p></div>{caption_html}</figure>"
            ),
        );
    }
    let mut extra = String::from(" controls");
    if block.prop_bool_or("autoplay", false) {
        extra.push_str(" autoplay muted");
    }
    if block.prop_bool_or("loop", false) {
        extra.push_str(" loop");
    }
    let poster = resolve_media_src(&block.prop_str_or("poster", ""));
    let poster_attr = if poster.is_empty() {
        String::new()
    } else {
        format!(" poster=\"{}\"", html_escape(&poster))
    };
    (
        classes,
        format!(
            "<figure class=\"video-figure\"><video class=\"video-el\" src=\"{}\" preload=\"metadata\" playsinline{poster_attr}{extra}></video>{caption_html}</figure>",
            html_escape(&src)
        ),
    )
}

fn render_links_inner(block: &Block, project: &Project) -> (String, String) {
    let raw = block.prop_str_or("items", "");
    let link_style = text_style_attr(block);
    let mut pills = String::new();
    for line in raw.lines() {
        let t = line.trim();
        if t.is_empty() {
            continue;
        }
        let (label, href_raw) = match t.split_once('|') {
            Some((a, b)) => (a.trim().to_string(), b.trim().to_string()),
            None => (t.to_string(), t.to_string()),
        };
        let href_raw = if href_raw.is_empty() {
            t.to_string()
        } else {
            href_raw
        };
        let label = if label.is_empty() {
            href_raw.clone()
        } else {
            label
        };
        let href = resolve_href(&href_raw, project);
        let _ = write!(
            pills,
            "<a class=\"link-pill\" href=\"{}\"{link_style}>{}</a>",
            html_escape(&href),
            html_escape(&label)
        );
    }
    if pills.is_empty() {
        pills.push_str("<span class=\"link-pill link-pill-empty\">链接待添加</span>");
    }
    let theme_class = ui_theme_class(ui_theme_of(block, project));
    (
        "block-links reveal".to_string(),
        format!("<div class=\"link-pills{theme_class}\">{pills}</div>"),
    )
}

fn render_gallery_inner(block: &Block) -> (String, String) {
    let raw = block.prop_str_or("items", "");
    let mut items = String::new();
    for line in raw.lines() {
        let t = line.trim();
        if t.is_empty() {
            continue;
        }
        let (src_raw, caption) = match t.split_once('|') {
            Some((a, b)) => (a.trim().to_string(), b.trim().to_string()),
            None => (t.to_string(), String::new()),
        };
        let src = resolve_media_src(&src_raw);
        if src.is_empty() {
            continue;
        }
        let cap_html = if caption.is_empty() {
            String::new()
        } else {
            format!(
                "<figcaption class=\"gallery-caption\">{}</figcaption>",
                html_escape(&caption)
            )
        };
        let _ = write!(
            items,
            "<figure class=\"gallery-item\"><img src=\"{}\" alt=\"{}\" loading=\"lazy\" decoding=\"async\">{}</figure>",
            html_escape(&src),
            html_escape(&caption),
            cap_html
        );
    }
    if items.is_empty() {
        items.push_str("<div class=\"gallery-empty\">✦ 相册待添加图片</div>");
    }
    (
        "block-gallery reveal".to_string(),
        format!("<div class=\"gallery-grid\">{items}</div>"),
    )
}

fn render_spacer_inner(block: &Block) -> (String, String) {
    let height = prop_int(block, "height").unwrap_or(48).clamp(0, 400);
    (
        "block-spacer reveal".to_string(),
        format!("<div class=\"spacer\" aria-hidden=\"true\" style=\"height:{height}px\"></div>"),
    )
}

/// 纯色背景区块：渲染一整块可调颜色 / 高度 / 圆角的色块。
fn render_colorblock_inner(block: &Block) -> (String, String) {
    let color = inline_color(&block.prop_str_or("color", "")).unwrap_or_else(|| "#a8e4f6".to_string());
    let height = prop_int(block, "height").unwrap_or(140).clamp(20, 1200);
    let radius = prop_int(block, "radius").unwrap_or(18).clamp(0, 64);
    (
        "block-colorblock reveal".to_string(),
        format!(
            "<div class=\"solid-colorbox\" style=\"background:{color};min-height:{height}px;border-radius:{radius}px;\"></div>"
        ),
    )
}

/// 特效显示名称（编辑器预览悬停标签用，同时写在 data-fx-name 属性上）。
fn effect_display_name(block: &Block) -> String {
    let kind = block.prop_str_or("effect", "typewriter");
    match kind.trim() {
        "custom" => {
            let name = block.prop_str_or("fxName", "");
            if name.trim().is_empty() {
                "自定义特效".to_string()
            } else {
                name.trim().to_string()
            }
        }
        "gradienttext" => "流光渐变文字".to_string(),
        "petals" => "飘落花瓣".to_string(),
        "stars" => "闪烁星光".to_string(),
        "cursor-glow" => "鼠标光晕".to_string(),
        _ => "打字机文字".to_string(),
    }
}

/// 粒子类特效是否是「整页全屏背景」模式：默认开启，可用详细设置里的 `fxBg` 关闭。
/// 粒子类特效包括：飘落花瓣（petals）、闪烁星光（stars）与自定义粒子预设（custom）。
fn effect_fx_bg(block: &Block, kind: &str) -> bool {
    if !matches!(kind, "petals" | "stars" | "custom") {
        return false;
    }
    block.prop("fxBg").and_then(Value::as_bool).unwrap_or(true)
}

/// 读取浮点属性（JSON 数字与数字字符串都兼容）。
fn prop_f64(block: &Block, key: &str) -> Option<f64> {
    match block.prop(key) {
        Some(Value::Number(n)) => n.as_f64(),
        Some(Value::String(s)) => s.trim().parse::<f64>().ok(),
        _ => None,
    }
}

/// 内置粒子特效（飘落花瓣 / 闪烁星光）的可调参数 → data 属性（数量 / 速度 / 颜色）。
fn particle_effect_attrs(block: &Block) -> String {
    let mut attrs = String::new();
    if let Some(n) = prop_int(block, "fxCount") {
        if (1..=120).contains(&n) {
            let _ = write!(attrs, " data-fx-count=\"{n}\"");
        }
    }
    if let Some(sp) = prop_f64(block, "fxSpeed") {
        if (0.2..=4.0).contains(&sp) {
            let text = format!("{:.2}", sp);
            let text = text.trim_end_matches('0').trim_end_matches('.');
            let _ = write!(attrs, " data-fx-speed=\"{text}\"");
        }
    }
    if let Some(color) = inline_color(&block.prop_str_or("fxColor", "")) {
        let _ = write!(attrs, " data-fx-color=\"{}\"", html_escape(&color));
    }
    attrs
}

/// 鼠标光晕的可调参数 → data 属性（大小 / 颜色）。
fn cursor_glow_attrs(block: &Block) -> String {
    let mut attrs = String::new();
    if let Some(size) = prop_int(block, "fxSize") {
        if (12..=200).contains(&size) {
            let _ = write!(attrs, " data-fx-size=\"{size}\"");
        }
    }
    if let Some(color) = inline_color(&block.prop_str_or("fxColor", "")) {
        let _ = write!(attrs, " data-fx-color=\"{}\"", html_escape(&color));
    }
    attrs
}

/// 效果库区块：内置特效（打字机 / 流光文字 / 花瓣 / 星光 / 鼠标光晕）。
fn render_effect_inner(block: &Block) -> (String, String) {
    let raw = block.prop_str_or("effect", "typewriter");
    let kind = raw.trim();
    let kind = if EFFECT_TYPES.contains(&kind) {
        kind
    } else {
        "typewriter"
    };
    let text_raw = block.prop_str_or("text", "");
    let text_default = match kind {
        "gradienttext" => "✨ 闪闪发光的文字 ✨",
        _ => "欢迎来到我的小站 ✦",
    };
    let text = if text_raw.trim().is_empty() {
        text_default
    } else {
        text_raw.trim()
    };
    let text_html = html_escape(text);
    match kind {
        "gradienttext" => (
            "block-effect effect-gradienttext reveal".to_string(),
            format!("<div class=\"fx-gradient-text\" data-fx-effect=\"gradienttext\">{text_html}</div>"),
        ),
        "petals" | "stars" => {
            // 粒子特效默认全屏生效（整页背景粒子）；关闭 fxBg 后只在区块位置显示
            let bg = effect_fx_bg(block, kind);
            let extra = particle_effect_attrs(block);
            if bg {
                (
                    format!("block-effect effect-fixed effect-{kind} effect-bg"),
                    format!(
                        "<div class=\"fx-preset fx-preset-{kind} fx-bg\" data-fx-effect=\"{kind}\" data-fx-bg=\"1\" aria-hidden=\"true\"{extra}></div>"
                    ),
                )
            } else {
                (
                    format!("block-effect effect-{kind} reveal"),
                    format!(
                        "<div class=\"fx-preset fx-preset-{kind}\" data-fx-effect=\"{kind}\" aria-hidden=\"true\"{extra}></div>"
                    ),
                )
            }
        }
        "cursor-glow" => (
            "block-effect effect-fixed effect-cursor-glow".to_string(),
            format!(
                "<div class=\"fx-cursor-glow\" data-fx-effect=\"cursor-glow\" aria-hidden=\"true\"{}></div>",
                cursor_glow_attrs(block)
            ),
        ),
        "custom" => {
            let cfg = block.prop_str_or("fxConfig", "");
            let cfg = cfg.trim();
            // 默认把自定义粒子特效作为「整个页面的背景粒子」渲染（可用详细设置里的 fxBg 关闭）
            let bg = effect_fx_bg(block, "custom");
            let config_attr = if cfg.is_empty() {
                String::new()
            } else {
                format!(" data-fx-config=\"{}\"", html_escape(cfg))
            };
            if bg {
                (
                    "block-effect effect-custom effect-fixed effect-bg".to_string(),
                    format!(
                        "<div class=\"fx-custom fx-bg\" data-fx-effect=\"custom\" data-fx-bg=\"1\"{config_attr} aria-hidden=\"true\"></div>"
                    ),
                )
            } else {
                (
                    "block-effect effect-custom reveal".to_string(),
                    format!(
                        "<div class=\"fx-custom\" data-fx-effect=\"custom\"{config_attr} aria-hidden=\"true\"></div>"
                    ),
                )
            }
        }
        _ => (
            "block-effect effect-typewriter reveal".to_string(),
            format!(
                "<div class=\"fx-typewriter\" data-fx-effect=\"typewriter\"><span class=\"fx-type-text\">{text_html}</span></div>"
            ),
        ),
    }
}

// ---------------------------------------------------------------------------
// CSS / JS / Favicon
// ---------------------------------------------------------------------------

/// 生成站点样式：主题变量 + 固定的样式模板。
pub fn render_css(project: &Project) -> String {
    let theme = ResolvedTheme::from_settings(&project.settings);
    let (pr, pg, pb) = hex_to_rgb(&theme.primary);
    let (ar, ag, ab) = hex_to_rgb(&theme.accent);
    let (br, bg, bb) = hex_to_rgb(&theme.background);
    let (sr, sg, sb) = hex_to_rgb(&theme.surface);
    let (tr, tg, tb) = hex_to_rgb(&theme.text);
    let (mr, mg, mb) = hex_to_rgb(&theme.muted);

    let vars = format!(
        "--primary: {primary}; --primary-rgb: {pr}, {pg}, {pb}; --on-primary: {on_primary};\n  \
         --accent: {accent}; --accent-rgb: {ar}, {ag}, {ab};\n  \
         --bg: {background}; --bg-rgb: {br}, {bg}, {bb};\n  \
         --surface: {surface}; --surface-rgb: {sr}, {sg}, {sb};\n  \
         --text: {text}; --text-rgb: {tr}, {tg}, {tb};\n  \
         --muted: {muted}; --muted-rgb: {mr}, {mg}, {mb};\n  \
         --font: {font};\n  \
         --container: 960px; --radius-sm: 12px; --radius-md: 18px; --radius-lg: 24px;",
        primary = theme.primary,
        on_primary = theme.on_primary,
        accent = theme.accent,
        background = theme.background,
        surface = theme.surface,
        text = theme.text,
        muted = theme.muted,
        font = font_stack(&theme.font),
    );
    SITE_CSS_TEMPLATE.replacen(THEME_VARS_MARKER, &vars, 1)
}

/// 站点脚本（静态内容，预览与导出完全一致）。
pub fn render_site_js() -> &'static str {
    SITE_JS
}

/// 是否启用了任一运行时前端外观 / 交互能力。
pub fn runtime_enabled(settings: &SiteSettings) -> bool {
    let rt = &settings.runtime;
    rt.appearance_panel
        || rt.dark_toggle
        || rt.site_search
        || rt.click_ripple
        || rt.page_intro
        || !matches!(rt.ambient_effect.trim(), "" | "none")
}

fn script_json(value: &serde_json::Value) -> String {
    serde_json::to_string(value)
        .unwrap_or_else(|_| "null".to_string())
        .replace("</", "<\\/")
}

/// 运行时外观配置（注入为 window.MOE_RUNTIME，供 site.js 的 setupRuntimeUI 使用）。
pub fn runtime_config_value(project: &Project) -> serde_json::Value {
    let rt = &project.settings.runtime;
    let ambient = match rt.ambient_effect.trim() {
        "stars" => "stars",
        "dome" => "dome",
        _ => "none",
    };
    serde_json::json!({
        "appearancePanel": rt.appearance_panel,
        "darkToggle": rt.dark_toggle,
        "siteSearch": rt.site_search,
        "clickRipple": rt.click_ripple,
        "pageIntro": rt.page_intro,
        "ambient": ambient,
    })
}

/// 前端访问后端所需的配置（window.MOE_BACKEND）。
pub fn backend_client_config_value(project: &Project) -> serde_json::Value {
    let b = &project.settings.backend;
    serde_json::json!({
        "enabled": b.enabled,
        "apiBase": "/api",
        "maxUploadMb": b.max_upload_mb.max(1),
    })
}

/// 模板与静态页面均可读取的站点模块信息（对应音乐社网站的 window.SITE_MODULES）。
pub fn site_modules_value(project: &Project) -> serde_json::Value {
    let pages: Vec<serde_json::Value> = project
        .pages
        .iter()
        .map(|p| {
            serde_json::json!({
                "id": p.id,
                "title": p.title,
                "slug": p.slug,
                "file": page_file_name(p),
                "isHome": p.is_home,
            })
        })
        .collect();
    serde_json::json!({
        "site": {
            "title": site_title_for_modules(project),
            "description": project.settings.site_description.trim(),
        },
        "pages": pages,
        "backend": backend_client_config_value(project),
    })
}

fn site_title_for_modules(project: &Project) -> String {
    let title = project.settings.site_title.trim();
    if !title.is_empty() {
        return title.to_string();
    }
    let name = project.name.trim();
    if !name.is_empty() {
        return name.to_string();
    }
    "我的小站".to_string()
}

/// 静态页面 / 后端模板通用的全局配置脚本（在 site.js 之前执行）。
pub fn global_config_script(project: &Project) -> String {
    format!(
        "<script id=\"moesite-runtime-config\">\nwindow.SITE_MODULES = {};\nwindow.MOE_BACKEND = {};\nwindow.MOE_RUNTIME = {};\n</script>\n",
        script_json(&site_modules_value(project)),
        script_json(&backend_client_config_value(project)),
        script_json(&runtime_config_value(project)),
    )
}

/// 根据主题色生成站点 favicon（SVG）。
pub fn render_favicon(project: &Project) -> String {
    let theme = ResolvedTheme::from_settings(&project.settings);
    format!(
        "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\"><defs><linearGradient id=\"g\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\"><stop offset=\"0\" stop-color=\"{}\"/><stop offset=\"1\" stop-color=\"{}\"/></linearGradient></defs><rect x=\"4\" y=\"4\" width=\"56\" height=\"56\" rx=\"18\" fill=\"url(#g)\"/><path d=\"M32 13 C34 22 38 26 47 28 C38 30 34 34 32 43 C30 34 26 30 17 28 C26 26 30 22 32 13 Z\" fill=\"#ffffff\"/><circle cx=\"46\" cy=\"17\" r=\"3\" fill=\"#ffffff\" opacity=\".85\"/></svg>",
        html_escape(&theme.primary),
        html_escape(&theme.accent)
    )
}
