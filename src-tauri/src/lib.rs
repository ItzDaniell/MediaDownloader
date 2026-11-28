use std::sync::Mutex;
use std::process::{Child, Command};
use tauri::{Manager, WindowEvent};

#[cfg(windows)]
use std::os::windows::process::CommandExt;

const CREATE_NO_WINDOW: u32 = 0x08000000;
const BACKEND_PORT: u16 = 5123;

struct BackendState {
    child: Mutex<Option<Child>>,
}

#[tauri::command]
fn get_backend_url() -> String {
    format!("http://127.0.0.1:{}", BACKEND_PORT)
}

#[tauri::command]
fn open_folder(path: String) -> Result<(), String> {
    let p = std::path::Path::new(&path);
    if !p.exists() {
        let _ = std::fs::create_dir_all(p);
    }

    #[cfg(target_os = "windows")]
    {
        Command::new("explorer")
            .arg(&path)
            .spawn()
            .map_err(|e| e.to_string())?;
    }

    #[cfg(target_os = "macos")]
    {
        Command::new("open")
            .arg(&path)
            .spawn()
            .map_err(|e| e.to_string())?;
    }

    #[cfg(target_os = "linux")]
    {
        Command::new("xdg-open")
            .arg(&path)
            .spawn()
            .map_err(|e| e.to_string())?;
    }

    Ok(())
}

fn is_backend_running() -> bool {
    if let Ok(stream) = std::net::TcpStream::connect(format!("127.0.0.1:{}", BACKEND_PORT)) {
        drop(stream);
        return true;
    }
    false
}

fn start_backend() -> Option<Child> {
    if is_backend_running() {
        println!("[Tauri] Backend .NET ya está activo en puerto {}", BACKEND_PORT);
        return None;
    }

    println!("[Tauri] Iniciando servicio backend .NET...");

    let current_pid = std::process::id().to_string();
    let exe_dir = std::env::current_exe()
        .ok()
        .and_then(|p| p.parent().map(|p| p.to_path_buf()))
        .unwrap_or_else(|| std::path::PathBuf::from("."));

    // 1. Buscar sidecar empaquetado junto al ejecutable de Tauri (Release)
    let candidates = [
        exe_dir.join("mediadownloader-core.exe"),
        exe_dir.join("MediaDownloader.Core.exe"),
        exe_dir.join("binaries").join("mediadownloader-core-x86_64-pc-windows-msvc.exe"),
    ];

    for bin_path in candidates {
        if bin_path.exists() {
            let mut cmd = Command::new(&bin_path);
            #[cfg(windows)]
            cmd.creation_flags(CREATE_NO_WINDOW);
            cmd.env("PORT", BACKEND_PORT.to_string());
            cmd.env("PARENT_PID", &current_pid);
            if let Ok(child) = cmd.spawn() {
                println!("[Tauri] Sidecar .NET iniciado ({:?}) con PID {}", bin_path, child.id());
                return Some(child);
            }
        }
    }

    // 2. Modo Desarrollo: ejecutar dotnet run
    let mut cmd = Command::new("dotnet");
    #[cfg(windows)]
    cmd.creation_flags(CREATE_NO_WINDOW);

    let project_path = if std::path::Path::new("src-backend/MediaDownloader.Core.csproj").exists() {
        "src-backend/MediaDownloader.Core.csproj"
    } else if std::path::Path::new("../src-backend/MediaDownloader.Core.csproj").exists() {
        "../src-backend/MediaDownloader.Core.csproj"
    } else {
        "src-backend/MediaDownloader.Core.csproj"
    };

    cmd.args(["run", "--project", project_path]);
    cmd.env("PORT", BACKEND_PORT.to_string());
    cmd.env("PARENT_PID", &current_pid);

    match cmd.spawn() {
        Ok(child) => {
            println!("[Tauri] Proceso .NET (dev) iniciado con PID {}", child.id());
            Some(child)
        }
        Err(err) => {
            eprintln!("[Tauri] Error iniciando backend .NET: {}", err);
            None
        }
    }
}

fn kill_backend(state: &BackendState) {
    if let Ok(mut lock) = state.child.lock() {
        if let Some(mut child) = lock.take() {
            println!("[Tauri] Cerrando proceso .NET (PID {})...", child.id());
            let _ = child.kill();
            let _ = child.wait();
        }
    }
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let child = start_backend();
    let backend_state = BackendState {
        child: Mutex::new(child),
    };

    tauri::Builder::default()
        .manage(backend_state)
        .plugin(tauri_plugin_opener::init())
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_shell::init())
        .plugin(tauri_plugin_process::init())
        .invoke_handler(tauri::generate_handler![get_backend_url, open_folder])
        .on_window_event(|window, event| {
            if let WindowEvent::Destroyed = event {
                let app = window.app_handle();
                if let Some(state) = app.try_state::<BackendState>() {
                    kill_backend(&state);
                }
            }
        })
        .build(tauri::generate_context!())
        .expect("error while running tauri application")
        .run(|app_handle, event| {
            if let tauri::RunEvent::ExitRequested { .. } = event {
                if let Some(state) = app_handle.try_state::<BackendState>() {
                    kill_backend(&state);
                }
            }
        });
}
