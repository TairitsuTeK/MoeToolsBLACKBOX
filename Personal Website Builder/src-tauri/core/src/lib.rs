//! 萌站工坊核心库（不依赖 Tauri 运行时）。
//!
//! 模块划分：
//! - [`models`]：项目数据结构（对应 project.json）
//! - [`validate`]：项目校验
//! - [`templates`]：内置模板
//! - [`project`]：项目的创建、打开、保存与图片导入
//! - [`render`]：把项目渲染为静态 HTML / CSS / JS（预览与导出共用同一套渲染）
//! - [`backend`]：生成 FastAPI（Python 3.12）+ Jinja2 后端代码
//! - [`export`]：导出静态网站到指定文件夹（同时导出 FastAPI 后端）
//! - [`preview`]：本地临时静态预览服务
//! - [`recent`]：最近打开列表的持久化
//! - [`error`]：统一错误类型

pub mod backend;
pub mod error;
pub mod export;
pub mod ffi;
pub mod models;
pub mod preview;
pub mod project;
pub mod recent;
pub mod render;
pub mod templates;
pub mod validate;
