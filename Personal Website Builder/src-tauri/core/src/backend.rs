//! FastAPI（Python 3.12）+ Jinja2 后端代码导出。
//!
//! 导出静态网站的同时，额外生成一套可以直接运行的后端：
//! - `backend/main.py`：FastAPI 应用（挂载静态目录、Jinja2Templates 渲染每个页面）
//! - `backend/requirements.txt`
//! - `backend/README.md`
//! - `backend/templates/base.html` + `backend/templates/pages/<页面文件>.html`
//! - `backend/static/`：style.css / site.js / favicon.svg / assets/

use crate::models::*;
use crate::render::{self, ResolvedTheme};

pub const REQUIREMENTS_TXT: &str = "fastapi>=0.115\nuvicorn[standard]>=0.30\njinja2>=3.1\npython-multipart>=0.0.9\n";

/// 把字符串写成 Python 字符串字面量（JSON 双引号字符串与 Python 语法兼容）。
fn py_str(value: &str) -> String {
    serde_json::to_string(value).unwrap_or_else(|_| "\"\"".to_string())
}

/// 用 `{% raw %}...{% endraw %}` 保护原样 HTML / CSS / JS，避免被 Jinja2 当作模板语法解析。
pub fn jinja_raw(content: &str) -> String {
    let safe = content.replace(
        "{% endraw %}",
        "{% endraw %}{{ '{% endraw %}' }}{% raw %}",
    );
    format!("{{% raw %}}{safe}{{% endraw %}}")
}

pub fn site_title_of(project: &Project) -> String {
    let settings = &project.settings;
    let mut site_title = if settings.site_title.trim().is_empty() {
        project.name.trim().to_string()
    } else {
        settings.site_title.trim().to_string()
    };
    if site_title.is_empty() {
        site_title = "我的小站".to_string();
    }
    site_title
}

fn decorations_of(project: &Project) -> &'static str {
    match project.settings.decorations.as_str() {
        "stars" => "stars",
        "none" => "none",
        _ => "petals",
    }
}

fn is_blank_page(project: &Project, page: &Page) -> bool {
    project.pages.len() == 1 && page.blocks.is_empty()
}

fn decoration_html_of(project: &Project, page: &Page) -> String {
    let decorations = decorations_of(project);
    if is_blank_page(project, page) || decorations == "none" {
        return String::new();
    }
    format!(
        "<div class=\"bg-deco\" aria-hidden=\"true\"><span class=\"glow glow-a\"></span><span class=\"glow glow-b\"></span><span class=\"glow glow-c\"></span></div>\n<div id=\"fx-layer\" class=\"fx-layer\" data-fx=\"{decorations}\" aria-hidden=\"true\"></div>"
    )
}

fn doc_title_of(site_title: &str, page: &Page) -> String {
    let page_title = if page.title.trim().is_empty() {
        site_title.to_string()
    } else {
        page.title.trim().to_string()
    };
    if page.is_home || page_title == site_title {
        site_title.to_string()
    } else {
        format!("{page_title} · {site_title}")
    }
}

fn nav_title_of(page: &Page) -> String {
    if page.title.trim().is_empty() {
        "未命名页面".to_string()
    } else {
        page.title.trim().to_string()
    }
}

// ---------------------------------------------------------------------------
// Jinja2 模板
// ---------------------------------------------------------------------------

/// 公共基础模板（Jinja2 继承 + 循环 + 条件 + 变量输出）。
pub const BASE_TEMPLATE: &str = r#"<!DOCTYPE html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>{{ doc_title }}</title>
  {% if description %}<meta name="description" content="{{ description }}">
  <meta property="og:description" content="{{ description }}">{% endif %}
  <meta name="theme-color" content="{{ theme_color }}">
  <meta property="og:title" content="{{ doc_title }}">
  <meta property="og:type" content="website">
  <link rel="icon" type="image/svg+xml" href="{{ favicon_url }}">
  {% if use_site_css %}<link rel="stylesheet" href="{{ css_url }}">{% endif %}
  {% if custom_css %}<style id="custom-css">
{{ custom_css|safe }}
</style>{% endif %}
  {{ global_config_html|safe }}
  {% if use_site_js %}<script src="{{ js_url }}" defer></script>{% endif %}
  {% block head_extra %}{% endblock %}
</head>
<body class="{{ body_class }}">
  {% if decoration_html %}{{ decoration_html|safe }}{% endif %}
  {% if show_header %}
  <header class="site-header">
    <div class="site-header-inner">
      <a class="site-brand" href="{{ home_url }}"><span class="brand-mark" aria-hidden="true">✦</span><span class="brand-name">{{ site_title }}</span></a>
      {% if nav|length > 1 %}
      <nav class="site-nav" aria-label="页面导航">
        {% for item in nav %}<a class="nav-link{% if item.active %} is-active{% endif %}" href="{{ item.url }}"{% if item.active %} aria-current="page"{% endif %}>{{ item.title }}</a>{% endfor %}
      </nav>
      {% endif %}
    </div>
  </header>
  {% endif %}
  <main class="site-main">
    <div class="container">
      {% block content %}{% endblock %}
    </div>
  </main>
  {% if show_footer %}<footer class="site-footer"><p>{{ footer_html|safe }}</p></footer>{% endif %}
  {% block scripts %}{% endblock %}
</body>
</html>
"#;

/// 单个页面的 Jinja2 模板：普通页面继承 base.html，页面有完整 HTML 覆盖时原样输出。
pub fn render_page_template(project: &Project, page: &Page) -> String {
    // 启用「Jinja2 动态模板」后，页面 HTML 不再包在 {% raw %} 中：
    // 可以在 HTML 区块 / 自定义 HTML 里直接使用 {{ backend_context.xxx }}、{% for %} 等语法接收后端输出。
    let dynamic = project.settings.backend.jinja_templates;
    if !page.custom_html.trim().is_empty() {
        return if dynamic {
            format!("{}\n", page.custom_html)
        } else {
            format!("{}\n", jinja_raw(&page.custom_html))
        };
    }
    let mut out = String::new();
    out.push_str("{% extends \"base.html\" %}\n");
    out.push_str("{% block content %}\n");
    let blocks = render::render_blocks_html(project, page);
    if !blocks.trim().is_empty() {
        if dynamic {
            out.push_str(&blocks);
        } else {
            out.push_str(&jinja_raw(&blocks));
        }
        out.push('\n');
    }
    out.push_str("{% endblock %}\n");
    if !page.custom_css.trim().is_empty() {
        out.push_str("{% block head_extra %}\n<style id=\"page-css\">");
        out.push_str(&jinja_raw(page.custom_css.trim()));
        out.push_str("</style>\n{% endblock %}\n");
    }
    if !page.custom_js.trim().is_empty() {
        out.push_str("{% block scripts %}\n<script id=\"page-js\">");
        out.push_str(&jinja_raw(page.custom_js.trim()));
        out.push_str("</script>\n{% endblock %}\n");
    }
    out
}

// ---------------------------------------------------------------------------
// main.py
// ---------------------------------------------------------------------------

const MAIN_PY_AFTER_PAGES: &str = r#"

def footer_html() -> str:
    """页脚文字：{year} 每次渲染时替换为当前年份。"""
    return FOOTER_TEMPLATE_HTML.replace("{year}", str(datetime.now().year))


def nav_items(active_slug: str) -> list[dict[str, Any]]:
    return [
        {"title": page["nav_title"], "url": page["path"], "active": page["slug"] == active_slug}
        for page in PAGES
    ]


def page_context(request: Request, page: dict[str, Any]) -> dict[str, Any]:
    # 公共样式 / 脚本始终引入；页面专属 CSS / JS 由页面模板的 block 追加在公共文件之后
    return {
        "request": request,
        "site_title": SITE_TITLE,
        "page_title": page["title"],
        "doc_title": page["doc_title"],
        "description": SITE_DESCRIPTION,
        "theme_color": THEME_COLOR,
        "show_header": page["show_header"],
        "show_footer": page["show_footer"],
        "home_url": HOME_URL,
        "css_url": "/static/style.css",
        "js_url": "/static/site.js",
        "favicon_url": "/static/favicon.svg",
        "body_class": page["body_class"],
        "decoration_html": page["decoration_html"],
        "nav": nav_items(page["slug"]),
        "footer_html": footer_html(),
        "custom_css": CUSTOM_CSS,
        "custom_js": CUSTOM_JS,
        "use_site_css": True,
        "use_site_js": True,
        # 前端接收后端输出的统一入口：
        # 模板里可直接用 {{ backend_context.xxx }}、{{ site.title }}、{{ frontend_config|tojson }} 等；
        # 前端脚本可读取 window.SITE_MODULES / window.MOE_BACKEND / window.MOE_RUNTIME，
        # 或用 window.MoeBackend.context() / list() / add() / upload() 等访问后端数据与文件。
        "global_config_html": GLOBAL_CONFIG_HTML,
        "site": SITE_INFO,
        "frontend_config": FRONTEND_CONFIG,
        "backend_context": load_backend_context(),
    }


def render_page(request: Request, page: dict[str, Any]) -> HTMLResponse:
    return templates.TemplateResponse(request, page["template"], page_context(request, page))


def _make_handler(page: dict[str, Any]):
    async def handler(request: Request) -> HTMLResponse:
        return render_page(request, page)

    return handler


for _page in PAGES:
    _slug = _page["slug"]
    _routes = ["/", "/index.html"] if _page["is_home"] else [f"/{_slug}", f"/{_slug}.html"]
    for _route in _routes:
        _suffix = _route.strip("/").replace(".", "_").replace("-", "_") or "home"
        app.add_api_route(
            _route,
            _make_handler(_page),
            methods=["GET"],
            response_class=HTMLResponse,
            include_in_schema=False,
            name=f"page_{_slug}_{_suffix}",
        )


if (STATIC_DIR / "assets").is_dir():
    # 兼容页面内容里的相对图片路径（assets/xxx.png）
    app.mount("/assets", StaticFiles(directory=str(STATIC_DIR / "assets")), name="assets")


@app.get("/style.css", include_in_schema=False)
async def style_css() -> FileResponse:
    return FileResponse(STATIC_DIR / "style.css")


@app.get("/site.js", include_in_schema=False)
async def site_js() -> FileResponse:
    return FileResponse(STATIC_DIR / "site.js")


@app.get("/favicon.svg", include_in_schema=False)
async def favicon_svg() -> FileResponse:
    return FileResponse(STATIC_DIR / "favicon.svg")


@app.get("/health", include_in_schema=False)
async def health() -> dict[str, str]:
    return {"status": "ok"}


if __name__ == "__main__":
    import uvicorn

    uvicorn.run("main:app", host="127.0.0.1", port=8000)
"#;

/// 动态后端（启用时）：SQLite 文档库与文件存储辅助函数。
const BACKEND_RUNTIME_STORAGE: &str = r#"
# ---------------------------------------------------------------------------
# 动态后端能力：SQLite 文档数据库 / 文件上传 / 服务端上下文
# ---------------------------------------------------------------------------
DATA_DIR = BASE_DIR / "data"
UPLOAD_DIR = DATA_DIR / "uploads"
DB_PATH = DATA_DIR / "app.db"
CONTEXT_PATH = DATA_DIR / "context.json"
DATA_DIR.mkdir(parents=True, exist_ok=True)
UPLOAD_DIR.mkdir(parents=True, exist_ok=True)


def now_text() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def get_db() -> sqlite3.Connection:
    conn = sqlite3.connect(str(DB_PATH), timeout=10.0)
    conn.row_factory = sqlite3.Row
    return conn


def load_backend_context() -> dict[str, Any]:
    try:
        if CONTEXT_PATH.exists():
            data = json.loads(CONTEXT_PATH.read_text(encoding="utf-8"))
            if isinstance(data, dict):
                return data
    except Exception:
        pass
    return dict(BACKEND_CONTEXT_DEFAULT)


def save_backend_context(context: dict[str, Any]) -> dict[str, Any]:
    if not isinstance(context, dict):
        raise ValueError("context must be a JSON object")
    CONTEXT_PATH.write_text(json.dumps(context, ensure_ascii=False, indent=2), encoding="utf-8")
    return context


def init_backend_storage() -> None:
    with get_db() as conn:
        conn.executescript("""
            CREATE TABLE IF NOT EXISTS documents (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                collection TEXT NOT NULL,
                data TEXT NOT NULL,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_documents_collection ON documents(collection);
            CREATE TABLE IF NOT EXISTS uploads (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                filename TEXT NOT NULL,
                stored_name TEXT NOT NULL,
                content_type TEXT,
                size INTEGER NOT NULL,
                created_at TEXT NOT NULL
            );
        """)
    if not CONTEXT_PATH.exists():
        save_backend_context(BACKEND_CONTEXT_DEFAULT)


def _doc_row(collection: str, row: sqlite3.Row) -> dict[str, Any]:
    try:
        data = json.loads(row["data"])
    except Exception:
        data = {}
    if not isinstance(data, dict):
        data = {"value": data}
    data["id"] = row["id"]
    data["_collection"] = row["collection"]
    data["_createdAt"] = row["created_at"]
    data["_updatedAt"] = row["updated_at"]
    return data


def db_list(collection: str, limit: int = 200, offset: int = 0) -> list[dict[str, Any]]:
    with get_db() as conn:
        rows = conn.execute(
            "SELECT * FROM documents WHERE collection = ? ORDER BY id DESC LIMIT ? OFFSET ?",
            (collection, max(1, min(int(limit), 1000)), max(0, int(offset))),
        ).fetchall()
    return [_doc_row(collection, row) for row in rows]


def db_get(collection: str, doc_id: int) -> dict[str, Any] | None:
    with get_db() as conn:
        row = conn.execute(
            "SELECT * FROM documents WHERE collection = ? AND id = ?", (collection, int(doc_id))
        ).fetchone()
    return _doc_row(collection, row) if row else None


def db_add(collection: str, data: dict[str, Any]) -> dict[str, Any]:
    payload = {k: v for k, v in (data or {}).items() if not str(k).startswith("_") and k != "id"}
    with get_db() as conn:
        cur = conn.execute(
            "INSERT INTO documents(collection, data, created_at, updated_at) VALUES (?, ?, ?, ?)",
            (collection, json.dumps(payload, ensure_ascii=False), now_text(), now_text()),
        )
        doc_id = cur.lastrowid
    return db_get(collection, doc_id) or {}


def db_update(collection: str, doc_id: int, data: dict[str, Any]) -> dict[str, Any] | None:
    current = db_get(collection, doc_id)
    if not current:
        return None
    payload = {k: v for k, v in current.items() if not str(k).startswith("_") and k != "id"}
    for k, v in (data or {}).items():
        if str(k).startswith("_") or k == "id":
            continue
        payload[k] = v
    with get_db() as conn:
        conn.execute(
            "UPDATE documents SET data = ?, updated_at = ? WHERE collection = ? AND id = ?",
            (json.dumps(payload, ensure_ascii=False), now_text(), collection, int(doc_id)),
        )
    return db_get(collection, doc_id)


def db_delete(collection: str, doc_id: int) -> bool:
    with get_db() as conn:
        cur = conn.execute(
            "DELETE FROM documents WHERE collection = ? AND id = ?", (collection, int(doc_id))
        )
        return cur.rowcount > 0
"#;

/// 动态后端（启用时）：REST 接口。
const BACKEND_RUNTIME_API: &str = r#"

def _safe_collection(name: str) -> str:
    if not re.match(r"^[A-Za-z0-9_-]{1,40}$", name or ""):
        raise HTTPException(status_code=400, detail="集合名称只能包含字母、数字、下划线和短横线")
    return name


def _safe_upload_name(name: str) -> str:
    base = os.path.basename(str(name or "file")).strip() or "file"
    base = re.sub(r"[^A-Za-z0-9._\-\u4e00-\u9fff]+", "_", base)[:80] or "file"
    return base


@app.get("/api/context")
async def api_context() -> dict[str, Any]:
    return {"ok": True, "context": load_backend_context(), "modules": FRONTEND_CONFIG}


@app.get("/api/db/{collection}")
async def api_db_list(collection: str, limit: int = 200, offset: int = 0) -> dict[str, Any]:
    return {"ok": True, "data": db_list(_safe_collection(collection), limit, offset)}


@app.post("/api/db/{collection}")
async def api_db_add(collection: str, request: Request) -> dict[str, Any]:
    try:
        payload = await request.json()
    except Exception:
        raise HTTPException(status_code=400, detail="请求体必须是 JSON")
    if not isinstance(payload, dict):
        raise HTTPException(status_code=400, detail="请求体必须是 JSON 对象")
    return {"ok": True, "data": db_add(_safe_collection(collection), payload)}


@app.get("/api/db/{collection}/{doc_id}")
async def api_db_get(collection: str, doc_id: int) -> dict[str, Any]:
    doc = db_get(_safe_collection(collection), doc_id)
    if not doc:
        raise HTTPException(status_code=404, detail="记录不存在")
    return {"ok": True, "data": doc}


@app.put("/api/db/{collection}/{doc_id}")
async def api_db_update(collection: str, doc_id: int, request: Request) -> dict[str, Any]:
    try:
        payload = await request.json()
    except Exception:
        raise HTTPException(status_code=400, detail="请求体必须是 JSON")
    if not isinstance(payload, dict):
        raise HTTPException(status_code=400, detail="请求体必须是 JSON 对象")
    doc = db_update(_safe_collection(collection), doc_id, payload)
    if not doc:
        raise HTTPException(status_code=404, detail="记录不存在")
    return {"ok": True, "data": doc}


@app.delete("/api/db/{collection}/{doc_id}")
async def api_db_delete(collection: str, doc_id: int) -> dict[str, Any]:
    if not db_delete(_safe_collection(collection), doc_id):
        raise HTTPException(status_code=404, detail="记录不存在")
    return {"ok": True}


@app.post("/api/upload")
async def api_upload(file: UploadFile = File(...)) -> dict[str, Any]:
    raw = await file.read()
    if len(raw) > MAX_UPLOAD_BYTES:
        raise HTTPException(status_code=413, detail=f"文件超过大小限制（{MAX_UPLOAD_MB} MB）")
    original = _safe_upload_name(file.filename or "file")
    ext = os.path.splitext(original)[1][:16]
    stored = f"{secrets.token_hex(8)}_{int(time.time())}{ext}"
    (UPLOAD_DIR / stored).write_bytes(raw)
    stamp = now_text()
    with get_db() as conn:
        cur = conn.execute(
            "INSERT INTO uploads(filename, stored_name, content_type, size, created_at) VALUES (?, ?, ?, ?, ?)",
            (original, stored, file.content_type or "application/octet-stream", len(raw), stamp),
        )
        file_id = cur.lastrowid
    return {
        "ok": True,
        "data": {
            "id": file_id, "filename": original, "storedName": stored,
            "contentType": file.content_type or "application/octet-stream",
            "size": len(raw), "url": f"/uploads/{stored}", "createdAt": stamp,
        },
    }


@app.get("/api/files")
async def api_files() -> dict[str, Any]:
    with get_db() as conn:
        rows = conn.execute(
            "SELECT id, filename, stored_name, content_type, size, created_at FROM uploads ORDER BY id DESC LIMIT 500"
        ).fetchall()
    return {
        "ok": True,
        "data": [
            {
                "id": r["id"], "filename": r["filename"], "storedName": r["stored_name"],
                "contentType": r["content_type"], "size": r["size"],
                "url": f"/uploads/{r['stored_name']}", "createdAt": r["created_at"],
            }
            for r in rows
        ],
    }


@app.delete("/api/files/{file_id}")
async def api_file_delete(file_id: int) -> dict[str, Any]:
    with get_db() as conn:
        row = conn.execute("SELECT stored_name FROM uploads WHERE id = ?", (file_id,)).fetchone()
        if not row:
            raise HTTPException(status_code=404, detail="文件不存在")
        conn.execute("DELETE FROM uploads WHERE id = ?", (file_id,))
    try:
        target = UPLOAD_DIR / row["stored_name"]
        if target.exists():
            target.unlink()
    except Exception:
        pass
    return {"ok": True}
"#;

/// 动态后端（启用时）：挂载上传目录、初始化存储并执行自定义 Python。
const BACKEND_RUNTIME_TAIL: &str = r#"

app.mount("/uploads", StaticFiles(directory=str(UPLOAD_DIR)), name="uploads")
init_backend_storage()

# ---- 自定义 Python：可注册新路由、读写 SQLite、写文件、更新服务端上下文 ----
try:
    _custom_ns = {
        "app": app, "json": json, "os": os, "re": re, "sqlite3": sqlite3, "secrets": secrets, "time": time,
        "Path": Path, "datetime": datetime, "Request": Request, "JSONResponse": JSONResponse,
        "HTMLResponse": HTMLResponse, "FileResponse": FileResponse, "UploadFile": UploadFile,
        "File": File, "Form": Form, "HTTPException": HTTPException, "templates": templates, "PAGES": PAGES,
        "DATA_DIR": DATA_DIR, "UPLOAD_DIR": UPLOAD_DIR, "DB_PATH": DB_PATH,
        "get_db": get_db, "now_text": now_text, "db_list": db_list, "db_get": db_get, "db_add": db_add,
        "db_update": db_update, "db_delete": db_delete,
        "load_backend_context": load_backend_context, "save_backend_context": save_backend_context,
    }
    exec(compile(CUSTOM_BACKEND_PY or "", "custom_backend.py", "exec"), _custom_ns)
except Exception:
    import logging as _logging
    _logging.exception("自定义后端 Python 执行失败")
"#;

/// 动态后端（未启用时）：保持模板上下文可用，但不创建数据库 / 上传目录。
const BACKEND_RUNTIME_DISABLED: &str = r#"

def load_backend_context() -> dict[str, Any]:
    return dict(BACKEND_CONTEXT_DEFAULT)


def save_backend_context(context: dict[str, Any]) -> dict[str, Any]:
    return context
"#;

/// 生成 `backend/main.py`：FastAPI + Jinja2Templates 应用（Python 3.12）。
pub fn render_main_py(project: &Project) -> String {
    use std::fmt::Write as _;

    let settings = &project.settings;
    let theme = ResolvedTheme::from_settings(settings);
    let site_title = site_title_of(project);
    let description = settings.site_description.trim();
    let footer_raw = if settings.footer_text.trim().is_empty() {
        DEFAULT_FOOTER_TEXT
    } else {
        settings.footer_text.trim()
    };
    let footer_template = render::html_escape(footer_raw)
        .replace("{siteTitle}", &render::html_escape(&site_title));
    let decorations = decorations_of(project);
    let mode_class = if theme.mode == "dark" {
        "mode-dark"
    } else {
        "mode-light"
    };
    let body_class = format!("{mode_class} fx-{decorations}");

    let mut out = String::new();
    out.push_str(
        r##"r"""萌站工坊导出的 FastAPI + Jinja2 后端（Python 3.12）。

运行方式：
    python -m venv .venv
    .venv\Scripts\activate        # Windows（macOS / Linux：source .venv/bin/activate）
    pip install -r requirements.txt
    uvicorn main:app --reload
然后访问 http://127.0.0.1:8000

说明：
- 模板位于 templates/：base.html 是公共布局，pages/ 下是每个页面的 Jinja2 模板
- 样式、脚本、站点图标与图片位于 static/（通过 /static 挂载）
- 页面列表见下方 PAGES，可自行增删路由或修改标题
"""

from __future__ import annotations

import json
import os
import re
import secrets
import sqlite3
import time
from datetime import datetime
from pathlib import Path
from typing import Any

from fastapi import FastAPI, File, Form, HTTPException, Request, UploadFile
from fastapi.responses import FileResponse, HTMLResponse, JSONResponse
from fastapi.staticfiles import StaticFiles
from fastapi.templating import Jinja2Templates

BASE_DIR = Path(__file__).resolve().parent
TEMPLATES_DIR = BASE_DIR / "templates"
STATIC_DIR = BASE_DIR / "static"

"##,
    );
    writeln!(
        out,
        "app = FastAPI(title={}, description={})",
        py_str(&site_title),
        py_str(description)
    )
    .unwrap();
    out.push_str("app.mount(\"/static\", StaticFiles(directory=str(STATIC_DIR)), name=\"static\")\n");
    out.push_str("templates = Jinja2Templates(directory=str(TEMPLATES_DIR))\n\n");
    writeln!(out, "SITE_TITLE = {}", py_str(&site_title)).unwrap();
    writeln!(out, "SITE_DESCRIPTION = {}", py_str(description)).unwrap();
    writeln!(out, "THEME_COLOR = {}", py_str(&theme.primary)).unwrap();
    writeln!(out, "CUSTOM_CSS = {}", py_str(settings.custom_css.trim())).unwrap();
    writeln!(out, "CUSTOM_JS = {}", py_str(settings.custom_js.trim())).unwrap();
    writeln!(out, "FOOTER_TEMPLATE_HTML = {}", py_str(&footer_template)).unwrap();
    out.push_str("HOME_URL = \"/\"\n\n");
    out.push_str("PAGES: list[dict[str, Any]] = [\n");
    for page in &project.pages {
        let file = render::page_file_name(page);
        let title = nav_title_of(page);
        let doc_title = doc_title_of(&site_title, page);
        let path = if page.is_home {
            "/".to_string()
        } else {
            format!("/{}", page.slug.trim())
        };
        let blank = is_blank_page(project, page);
        let show_header = !blank && settings.show_header;
        let show_footer = !blank && settings.show_footer;
        let page_body_class = if blank {
            "page-blank".to_string()
        } else {
            body_class.clone()
        };
        let decoration_html = decoration_html_of(project, page);
        let has_custom_css = !page.custom_css.trim().is_empty();
        let has_custom_js = !page.custom_js.trim().is_empty();
        out.push_str("    {\n");
        writeln!(out, "        \"slug\": {},", py_str(page.slug.trim())).unwrap();
        writeln!(out, "        \"template\": {},", py_str(&format!("pages/{file}"))).unwrap();
        writeln!(out, "        \"title\": {},", py_str(&title)).unwrap();
        writeln!(out, "        \"nav_title\": {},", py_str(&title)).unwrap();
        writeln!(out, "        \"is_home\": {},", if page.is_home { "True" } else { "False" }).unwrap();
        writeln!(out, "        \"path\": {},", py_str(&path)).unwrap();
        writeln!(out, "        \"doc_title\": {},", py_str(&doc_title)).unwrap();
        writeln!(out, "        \"body_class\": {},", py_str(&page_body_class)).unwrap();
        writeln!(out, "        \"show_header\": {},", if show_header { "True" } else { "False" }).unwrap();
        writeln!(out, "        \"show_footer\": {},", if show_footer { "True" } else { "False" }).unwrap();
        writeln!(out, "        \"decoration_html\": {},", py_str(&decoration_html)).unwrap();
        writeln!(out, "        \"has_custom_css\": {},", if has_custom_css { "True" } else { "False" }).unwrap();
        writeln!(out, "        \"has_custom_js\": {},", if has_custom_js { "True" } else { "False" }).unwrap();
        out.push_str("    },\n");
    }
    out.push_str("]\n");

    // 动态后端 / 运行时外观配置（对应音乐社网站的 window.SITE_MODULES、FastAPI 数据接口等）
    let site_info = serde_json::json!({
        "title": site_title,
        "description": description,
    });
    let backend_client = render::backend_client_config_value(project);
    let runtime_cfg = render::runtime_config_value(project);
    let modules = render::site_modules_value(project);
    let context_default: serde_json::Value = serde_json::from_str(settings.backend.context_json.trim())
        .ok()
        .filter(|v: &serde_json::Value| v.is_object())
        .unwrap_or_else(|| serde_json::json!({}));
    let py_json = |v: &serde_json::Value| serde_json::to_string(v).unwrap_or_else(|_| "{}".to_string());
    let upload_mb = settings.backend.max_upload_mb.max(1);
    let enabled = settings.backend.enabled;
    writeln!(out, "SITE_INFO = json.loads({})", py_str(&py_json(&site_info))).unwrap();
    writeln!(out, "BACKEND_ENABLED = {}", if enabled { "True" } else { "False" }).unwrap();
    writeln!(
        out,
        "JINJA_TEMPLATES = {}",
        if settings.backend.jinja_templates { "True" } else { "False" }
    )
    .unwrap();
    writeln!(out, "MAX_UPLOAD_MB = {upload_mb}").unwrap();
    writeln!(out, "MAX_UPLOAD_BYTES = {upload_mb} * 1024 * 1024").unwrap();
    writeln!(out, "BACKEND_CONTEXT_DEFAULT = json.loads({})", py_str(&py_json(&context_default))).unwrap();
    writeln!(out, "CUSTOM_BACKEND_PY = {}", py_str(settings.backend.custom_python.trim())).unwrap();
    writeln!(out, "BACKEND_CLIENT_CONFIG = json.loads({})", py_str(&py_json(&backend_client))).unwrap();
    writeln!(out, "RUNTIME_CONFIG = json.loads({})", py_str(&py_json(&runtime_cfg))).unwrap();
    writeln!(out, "FRONTEND_CONFIG = json.loads({})", py_str(&py_json(&modules))).unwrap();
    writeln!(out, "GLOBAL_CONFIG_HTML = {}", py_str(&render::global_config_script(project))).unwrap();
    if enabled {
        out.push_str(BACKEND_RUNTIME_STORAGE);
        out.push_str(BACKEND_RUNTIME_API);
        out.push_str(BACKEND_RUNTIME_TAIL);
    } else {
        out.push_str(BACKEND_RUNTIME_DISABLED);
    }
    out.push('\n');
    out.push_str(MAIN_PY_AFTER_PAGES);
    out
}

/// 后端使用说明（backend/README.md）。
pub fn render_backend_readme(project: &Project) -> String {
    let site_title = site_title_of(project);
    let mut out = format!("# {site_title} · FastAPI + Jinja2 后端\n\n");
    out.push_str(README_BODY);
    if project.settings.backend.enabled {
        out.push_str(README_DYNAMIC);
    }
    if project.settings.backend.jinja_templates {
        out.push_str(README_JINJA);
    }
    out
}

const README_DYNAMIC: &str = r#"
## 动态后端能力（已启用）

- `GET /api/context`：返回 `data/context.json` 中的服务端上下文与站点模块配置（`FRONTEND_CONFIG`）。
- `GET /api/db/{collection}`：读取文档集合（支持 `limit` / `offset`）；`POST /api/db/{collection}` 写入文档；`GET|PUT|DELETE /api/db/{collection}/{id}` 读取 / 更新 / 删除。数据保存在 `data/app.db`（SQLite 表 `documents`）。
- `POST /api/upload`：`multipart/form-data` 字段 `file`，写入 `data/uploads/` 并记录到 SQLite 表 `uploads`；`GET /api/files` 列出上传文件；`DELETE /api/files/{id}` 删除；文件通过 `/uploads/<storedName>` 访问。
- 自定义 Python（站点设置里的「自定义后端 Python」）会追加到 `main.py` 中执行，可使用 `app`、`Request`、`JSONResponse`、`get_db()`、`db_list/db_get/db_add/db_update/db_delete`、`load_backend_context()`、`save_backend_context()`、`DATA_DIR`、`UPLOAD_DIR`、`DB_PATH` 等。
- 前端桥接（`static/site.js`）：`window.MoeBackend` 提供 `request / context / list / get / add / update / remove / upload / files / removeFile`；页面同时可读取 `window.SITE_MODULES`、`window.MOE_BACKEND`、`window.MOE_RUNTIME`。
- 需要安装 `python-multipart`（已写入 `requirements.txt`）以支持文件上传。

```js
MoeBackend.context().then(r => console.log(r.context));
MoeBackend.add('notes', { text: 'hello' }).then(() => MoeBackend.list('notes'));
MoeBackend.upload(fileInput.files[0]).then(r => console.log(r.data.url));
```
"#;

const README_JINJA: &str = r#"
## Jinja2 动态模板（已启用）

页面区块 HTML 不再包在 `{% raw %}` 中，可直接使用 Jinja2 语法接收后端输出：

```html
<p>{{ backend_context.announcement }}</p>
<p>{{ site.title }} — {{ frontend_config.pages|length }} 个页面</p>
{% for item in backend_context.items %}<li>{{ item }}</li>{% endfor %}
```

上下文包含：`site`（标题 / 描述）、`frontend_config`（站点模块与页面）、`backend_context`（`data/context.json`，可由自定义 Python 调用 `save_backend_context()` 更新）、`pages`、`doc_title` 等。页面专属 CSS / JS 仍按原样输出，不会被 Jinja2 解析。
"#;

const README_BODY: &str = r#"这套后端由「萌站工坊」随静态网站一起导出，基于 **FastAPI** + **Jinja2**（需要 **Python 3.12**）。

## 目录结构

```text
backend/
├─ main.py                 # FastAPI 应用入口（路由 / 静态目录 / Jinja2Templates）
├─ requirements.txt        # 依赖：fastapi、uvicorn、jinja2
├─ templates/
│  ├─ base.html            # 公共布局（页头导航循环、页脚、样式/脚本引用）
│  └─ pages/*.html         # 每个页面对应的 Jinja2 模板
└─ static/                 # style.css / site.js / favicon.svg / assets/
```

## 运行

```powershell
cd backend
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn main:app --reload
```

打开 <http://127.0.0.1:8000> 即可查看网站；交互式接口文档在 <http://127.0.0.1:8000/docs>。

## 说明

- `main.py` 里的 `PAGES` 列出了所有页面（别名、模板、路径、标题、是否显示页头页脚等），可以按需增删或改成数据库驱动。
- `templates/base.html` 使用 Jinja2 的 `{% extends %}` / `{% block %}` / `{% for %}` 语法；每个页面的区块内容包在 `{% raw %}` 中，避免用户写的 HTML / JS 里的花括号被当成模板语法。
- 如果页面在编辑器里保存过「页面代码」覆盖（自定义 HTML / CSS / JS），导出的模板会自动使用对应的覆盖内容。
"#;
