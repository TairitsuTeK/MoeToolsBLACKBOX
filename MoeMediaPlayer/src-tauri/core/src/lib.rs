//! 萌站播放器核心库：与 MoeSiteStudio 相同的架构 —— Rust cdylib 通过单一 C ABI 入口
//! `media_call(method, payload)` 为 WPF 前端提供媒体探测、目录扫描与格式支持信息。

use serde_json::{json, Value};
use std::ffi::{CStr, CString};
use std::os::raw::c_char;
use std::path::Path;
use std::process::Command;

#[cfg(windows)]
use std::os::windows::process::CommandExt;

const VIDEO_EXTS: [&str; 17] = [
    "mp4", "m4v", "mkv", "avi", "mov", "wmv", "flv", "webm", "mpg", "mpeg", "ts", "m2ts", "3gp",
    "ogv", "rmvb", "rm", "vob",
];
const AUDIO_EXTS: [&str; 17] = [
    "mp3", "wav", "flac", "aac", "ogg", "oga", "m4a", "wma", "opus", "ape", "alac", "aiff", "aif",
    "ac3", "dts", "mka", "amr",
];

fn run_hidden(program: &str, args: &[&str]) -> Result<(bool, String, String), String> {
    let mut cmd = Command::new(program);
    cmd.args(args);
    #[cfg(windows)]
    {
        cmd.creation_flags(0x08000000); // CREATE_NO_WINDOW
    }
    let output = cmd.output().map_err(|e| format!("无法启动 {}：{}", program, e))?;
    Ok((
        output.status.success(),
        String::from_utf8_lossy(&output.stdout).to_string(),
        String::from_utf8_lossy(&output.stderr).to_string(),
    ))
}

fn parse_rate(s: &str) -> f64 {
    if let Some((a, b)) = s.split_once('/') {
        let n: f64 = a.trim().parse().unwrap_or(0.0);
        let d: f64 = b.trim().parse().unwrap_or(0.0);
        if d > 0.0 {
            return (n / d * 100.0).round() / 100.0;
        }
    }
    s.trim().parse().unwrap_or(0.0)
}

fn codec_label(codec: &str) -> String {
    match codec.to_ascii_lowercase().as_str() {
        "h264" => "H.264".into(),
        "hevc" => "H.265 / HEVC".into(),
        "av1" => "AV1".into(),
        "vp9" => "VP9".into(),
        "vp8" => "VP8".into(),
        "mpeg4" => "MPEG-4".into(),
        "mpeg2video" => "MPEG-2".into(),
        "aac" => "AAC".into(),
        "mp3" => "MP3".into(),
        "opus" => "Opus".into(),
        "vorbis" => "Vorbis".into(),
        "flac" => "FLAC".into(),
        "alac" => "ALAC".into(),
        "pcm_s16le" | "pcm_s24le" | "pcm_s32le" | "pcm_f32le" => "PCM".into(),
        "wmav2" | "wma" => "WMA".into(),
        "ac3" => "AC-3".into(),
        "eac3" => "E-AC-3".into(),
        "dts" => "DTS".into(),
        "" => "未知".into(),
        other => other.to_ascii_uppercase(),
    }
}

fn channel_label(channels: i64, layout: &str) -> String {
    if !layout.is_empty() {
        return match layout {
            "mono" => "单声道".into(),
            "stereo" => "立体声".into(),
            "5.1" | "5.1(side)" => "5.1 环绕声".into(),
            "7.1" => "7.1 环绕声".into(),
            other => other.to_string(),
        };
    }
    match channels {
        1 => "单声道".into(),
        2 => "立体声".into(),
        n if n > 2 => format!("{} 声道", n),
        _ => String::new(),
    }
}

/// FFprobe 探测：支持几乎所有容器 / 编码格式，返回统一的元数据视图。
pub fn probe(path: &str, ffprobe: &str) -> Result<Value, String> {
    let p = Path::new(path);
    if !p.exists() {
        return Err(format!("文件不存在：{}", path));
    }
    let (ok, stdout, stderr) = run_hidden(
        ffprobe,
        &["-v", "error", "-print_format", "json", "-show_format", "-show_streams", path],
    )?;
    if !ok && stdout.trim().is_empty() {
        return Err(if stderr.trim().is_empty() {
            "ffprobe 探测失败".into()
        } else {
            stderr.trim().to_string()
        });
    }
    let root: Value = serde_json::from_str(&stdout).map_err(|e| format!("解析探测结果失败：{}", e))?;
    let format = &root["format"];
    let format_name = format["format_name"].as_str().unwrap_or("").to_string();
    let long_name = format["long_name"]
        .as_str()
        .or_else(|| format["format_long_name"].as_str())
        .unwrap_or("")
        .to_string();
    let duration_ms = format["duration"]
        .as_str()
        .and_then(|s| s.parse::<f64>().ok())
        .map(|s| (s * 1000.0).round() as i64)
        .unwrap_or(0);
    let bit_rate = format["bit_rate"]
        .as_str()
        .and_then(|s| s.parse::<i64>().ok())
        .unwrap_or(0);
    let size = format["size"]
        .as_str()
        .and_then(|s| s.parse::<i64>().ok())
        .or_else(|| std::fs::metadata(p).ok().map(|m| m.len() as i64))
        .unwrap_or(0);

    let mut video: Option<Value> = None;
    let mut audio: Option<Value> = None;
    let mut has_attached_pic = false;
    let mut stream_count = 0;
    if let Some(streams) = root["streams"].as_array() {
        stream_count = streams.len();
        for s in streams {
            let kind = s["codec_type"].as_str().unwrap_or("");
            let attached = s["disposition"]["attached_pic"].as_i64().unwrap_or(0) == 1;
            if kind == "video" && !attached && video.is_none() {
                let codec = s["codec_name"].as_str().unwrap_or("");
                let w = s["width"].as_i64().unwrap_or(0);
                let h = s["height"].as_i64().unwrap_or(0);
                let fps = parse_rate(s["avg_frame_rate"].as_str().unwrap_or("0/0"));
                let pix = s["pix_fmt"].as_str().unwrap_or("");
                let mut label = codec_label(codec);
                if w > 0 && h > 0 {
                    label.push_str(&format!(" · {}×{}", w, h));
                }
                if fps > 0.0 {
                    label.push_str(&format!(" · {}fps", fps));
                }
                video = Some(json!({
                    "codec": codec,
                    "codecLabel": codec_label(codec),
                    "width": w,
                    "height": h,
                    "fps": fps,
                    "pixFmt": pix,
                    "label": label,
                }));
            } else if kind == "audio" && audio.is_none() {
                let codec = s["codec_name"].as_str().unwrap_or("");
                let channels = s["channels"].as_i64().unwrap_or(0);
                let layout = s["channel_layout"].as_str().unwrap_or("");
                let rate = s["sample_rate"].as_str().and_then(|v| v.parse::<i64>().ok()).unwrap_or(0);
                let mut label = codec_label(codec);
                let ch = channel_label(channels, layout);
                if !ch.is_empty() {
                    label.push_str(&format!(" · {}", ch));
                }
                if rate > 0 {
                    label.push_str(&format!(" · {:.1}kHz", rate as f64 / 1000.0));
                }
                audio = Some(json!({
                    "codec": codec,
                    "codecLabel": codec_label(codec),
                    "channels": channels,
                    "channelLayout": layout,
                    "sampleRate": rate,
                    "label": label,
                }));
            } else if kind == "video" && attached {
                has_attached_pic = true;
            }
        }
    }
    if video.is_none() {
        has_attached_pic = has_attached_pic && audio.is_some();
    }
    let name = p
        .file_name()
        .and_then(|n| n.to_str())
        .unwrap_or("未命名媒体")
        .to_string();
    let ext = p
        .extension()
        .and_then(|e| e.to_str())
        .unwrap_or("")
        .to_ascii_lowercase();
    let is_video = video.is_some();
    Ok(json!({
        "path": path,
        "name": name,
        "ext": ext,
        "size": size,
        "durationMs": duration_ms,
        "bitRate": bit_rate,
        "formatName": format_name,
        "formatLongName": if long_name.is_empty() { format_name.clone() } else { long_name },
        "streamCount": stream_count,
        "hasAttachedPic": has_attached_pic,
        "isVideo": is_video,
        "isAudioOnly": !is_video,
        "video": video,
        "audio": audio,
    }))
}

fn is_media_ext(ext: &str) -> Option<bool> {
    let e = ext.to_ascii_lowercase();
    if VIDEO_EXTS.contains(&e.as_str()) {
        Some(true)
    } else if AUDIO_EXTS.contains(&e.as_str()) {
        Some(false)
    } else {
        None
    }
}

/// 扫描文件夹（不递归）里的音视频文件，按文件名排序。
pub fn list_folder(folder: &str) -> Result<Value, String> {
    let dir = Path::new(folder);
    if !dir.is_dir() {
        return Err(format!("文件夹不存在：{}", folder));
    }
    let mut items: Vec<(String, String, String, bool)> = Vec::new();
    let rd = std::fs::read_dir(dir).map_err(|e| format!("读取文件夹失败：{}", e))?;
    for entry in rd.flatten() {
        let path = entry.path();
        if !path.is_file() {
            continue;
        }
        let ext = path.extension().and_then(|e| e.to_str()).unwrap_or("").to_ascii_lowercase();
        if let Some(is_video) = is_media_ext(&ext) {
            let name = path.file_name().and_then(|n| n.to_str()).unwrap_or("").to_string();
            if name.starts_with('.') {
                continue;
            }
            items.push((name.to_lowercase(), name, path.to_string_lossy().to_string(), is_video));
        }
    }
    items.sort_by(|a, b| a.0.cmp(&b.0));
    let arr: Vec<Value> = items
        .into_iter()
        .map(|(_, name, path, is_video)| {
            let ext = Path::new(&path)
                .extension()
                .and_then(|e| e.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            json!({ "name": name, "path": path, "ext": ext, "isVideo": is_video })
        })
        .collect();
    Ok(json!({ "folder": folder, "count": arr.len(), "items": arr }))
}

/// 格式支持清单（前端展示用）。
pub fn formats() -> Value {
    let mut exts: Vec<String> = Vec::new();
    for e in VIDEO_EXTS.iter().chain(AUDIO_EXTS.iter()) {
        exts.push(e.to_string());
    }
    json!({
        "engine": "FFmpeg (ffplay + ffprobe)",
        "videoFormats": VIDEO_EXTS,
        "audioFormats": AUDIO_EXTS,
        "extensions": exts,
        "version": env!("CARGO_PKG_VERSION")
    })
}

fn dispatch(method: &str, payload: &Value) -> Result<Value, (String, String)> {
    match method {
        "media.ping" => Ok(json!({ "ok": true, "version": env!("CARGO_PKG_VERSION") })),
        "media.formats" => Ok(formats()),
        "media.probe" => {
            let path = payload["path"].as_str().unwrap_or("");
            let ffprobe = payload["ffprobe"].as_str().unwrap_or("ffprobe");
            probe(path, ffprobe).map_err(|e| ("probe".into(), e))
        }
        "media.listFolder" => {
            let folder = payload["folder"].as_str().unwrap_or("");
            list_folder(folder).map_err(|e| ("folder".into(), e))
        }
        other => Err(("unknown_method".into(), format!("未知的核心方法：{}", other))),
    }
}

#[no_mangle]
pub extern "C" fn media_call(method: *const c_char, payload: *const c_char) -> *mut c_char {
    let result = std::panic::catch_unwind(|| {
        let method = unsafe { CStr::from_ptr(method) }.to_string_lossy().to_string();
        let payload_str = unsafe { CStr::from_ptr(payload) }.to_string_lossy().to_string();
        let payload: Value = serde_json::from_str(&payload_str).unwrap_or(Value::Null);
        match dispatch(&method, &payload) {
            Ok(data) => json!({ "ok": true, "data": data }),
            Err((code, message)) => json!({ "ok": false, "error": { "code": code, "message": message } }),
        }
    });
    let text = match result {
        Ok(v) => v.to_string(),
        Err(_) => json!({ "ok": false, "error": { "code": "panic", "message": "核心发生内部错误" } }).to_string(),
    };
    CString::new(text.replace('\0', " "))
        .map(|s| s.into_raw())
        .unwrap_or(std::ptr::null_mut())
}

#[no_mangle]
pub extern "C" fn media_free(ptr: *mut c_char) {
    if !ptr.is_null() {
        unsafe {
            let _ = CString::from_raw(ptr);
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn formats_contains_common_types() {
        let f = formats();
        assert!(f["videoFormats"].as_array().unwrap().iter().any(|v| v == "mkv"));
        assert!(f["audioFormats"].as_array().unwrap().iter().any(|v| v == "flac"));
    }

    #[test]
    fn list_folder_detects_media() {
        let dir = std::env::temp_dir().join("moemedia-test-folder");
        let _ = std::fs::create_dir_all(&dir);
        let _ = std::fs::write(dir.join("a.mp4"), b"x");
        let _ = std::fs::write(dir.join("b.flac"), b"x");
        let _ = std::fs::write(dir.join("readme.txt"), b"x");
        let res = list_folder(dir.to_str().unwrap()).unwrap();
        assert_eq!(res["count"].as_i64().unwrap(), 2);
        let _ = std::fs::remove_dir_all(&dir);
    }
}


