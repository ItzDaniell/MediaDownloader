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

fn is_backend_running() -> bool {
    // Simple TCP connection check on localhost port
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

    let exe_dir = std::env::current_exe()
        .ok()
        .and_then(|p| p.parent().map(|p| p.to_path_buf()))
        .unwrap_or_else(|| std::path::PathBuf::from("."));

    // 1. Probar binario empaquetado en release junto a la app
    let release_bin = exe_dir.join("MediaDownloader.Core.exe");
    if release_bin.exists() {
        let mut cmd = Command::new(&release_bin);
        #[cfg(windows)]
        cmd.creation_flags(CREATE_NO_WINDOW);
        cmd.env("PORT", BACKEND_PORT.to_string());
        if let Ok(child) = cmd.spawn() {
            return Some(child);
        }
    }

    // 2. Modo Desarrollo: ejecutar dotnet run
    let mut cmd = Command::new("dotnet");
    #[cfg(windows)]
    cmd.creation_flags(CREATE_NO_WINDOW);

    // Buscar la ruta de src-backend relativa al directorio actual
    let project_path = if std::path::Path::new("src-backend/MediaDownloader.Core.csproj").exists() {
        "src-backend/MediaDownloader.Core.csproj"
    } else if std::path::Path::new("../src-backend/MediaDownloader.Core.csproj").exists() {
        "../src-backend/MediaDownloader.Core.csproj"
    } else {
        "src-backend/MediaDownloader.Core.csproj"
    };

    cmd.args(["run", "--project", project_path]);
    cmd.env("PORT", BACKEND_PORT.to_string());

    match cmd.spawn() {
        Ok(child) => {
            println!("[Tauri] Proceso .NET iniciado con PID {}", child.id());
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
        .invoke_handler(tauri::generate_handler![get_backend_url])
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
