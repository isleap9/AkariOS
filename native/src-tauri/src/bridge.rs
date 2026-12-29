use serde_json::{json, Value};
use std::io::{BufRead, BufReader, Write};
use std::path::PathBuf;
use std::process::{Child, ChildStdin, ChildStdout, Command, Stdio};

struct Running {
    child: Child,
    stdin: ChildStdin,
    stdout: BufReader<ChildStdout>,
}

pub struct Bridge {
    child: Option<Running>,
    next_id: u64,
    script: PathBuf,
    root: PathBuf,
}

fn locate_paths() -> (PathBuf, PathBuf) {
    let manifest = PathBuf::from(env!("CARGO_MANIFEST_DIR"));
    let default_script = manifest.join("..").join("bridge").join("Bridge.ps1");
    let script = if let Ok(value) = std::env::var("AKARI_BRIDGE") {
        PathBuf::from(value)
    } else {
        let mut found = None;
        if default_script.exists() {
            found = Some(default_script.clone());
        }
        if found.is_none() {
            if let Ok(exe) = std::env::current_exe() {
                let mut current = exe.parent().map(PathBuf::from);
                while let Some(dir) = current {
                    let candidate = dir.join("bridge").join("Bridge.ps1");
                    if candidate.exists() {
                        found = Some(candidate);
                        break;
                    }
                    current = dir.parent().map(PathBuf::from);
                }
            }
        }
        found.unwrap_or(default_script)
    };
    let root = if let Ok(value) = std::env::var("AKARI_ROOT") {
        PathBuf::from(value)
    } else {
        manifest.join("..").join("..").join("src")
    };
    (script, root)
}

impl Bridge {
    pub fn new() -> Self {
        let (script, root) = locate_paths();
        Self {
            child: None,
            next_id: 0,
            script,
            root,
        }
    }

    fn reset(&mut self) {
        if let Some(mut run) = self.child.take() {
            let _ = run.child.kill();
            let _ = run.child.wait();
        }
    }

    fn spawn(&mut self) -> Result<(), String> {
        let mut command = Command::new("powershell.exe");
        command
            .args(["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass"])
            .arg("-File")
            .arg(&self.script)
            .arg("-Root")
            .arg(&self.root)
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::null());
        #[cfg(windows)]
        {
            use std::os::windows::process::CommandExt;
            command.creation_flags(0x08000000);
        }
        let mut child = command
            .spawn()
            .map_err(|error| format!("could not start PowerShell bridge: {error}"))?;
        let stdin = child
            .stdin
            .take()
            .ok_or_else(|| "could not open bridge stdin".to_string())?;
        let stdout = child
            .stdout
            .take()
            .ok_or_else(|| "could not open bridge stdout".to_string())?;
        self.child = Some(Running {
            child,
            stdin,
            stdout: BufReader::new(stdout),
        });
        Ok(())
    }

    fn exchange(
        &mut self,
        line: &str,
        id: u64,
        emit: &mut dyn FnMut(&str),
    ) -> Result<Value, String> {
        let run = self
            .child
            .as_mut()
            .ok_or_else(|| "bridge is not running".to_string())?;
        run.stdin
            .write_all(line.as_bytes())
            .and_then(|_| run.stdin.write_all(b"\n"))
            .and_then(|_| run.stdin.flush())
            .map_err(|error| format!("bridge write failed: {error}"))?;
        loop {
            let mut output = String::new();
            let read = run
                .stdout
                .read_line(&mut output)
                .map_err(|error| format!("bridge read failed: {error}"))?;
            if read == 0 {
                return Err("bridge closed its output".into());
            }
            let Some(json_line) = output.strip_prefix("@@AKARI@@") else {
                let log = output.trim_end();
                if !log.is_empty() {
                    emit(log);
                }
                continue;
            };
            let response: Value = serde_json::from_str(json_line.trim())
                .map_err(|error| format!("invalid bridge response: {error}"))?;
            if let Some(response_id) = response.get("id").and_then(|value| value.as_u64()) {
                if response_id != id {
                    continue;
                }
            }
            return Ok(response);
        }
    }

    pub fn request(&mut self, cmd: &str, extra: Value) -> Result<Value, String> {
        self.request_emit(cmd, extra, &mut |_| {})
    }

    pub fn request_emit(
        &mut self,
        cmd: &str,
        extra: Value,
        emit: &mut dyn FnMut(&str),
    ) -> Result<Value, String> {
        let mut last_error = "bridge request failed".to_string();
        for _ in 0..2 {
            if self.child.is_none() {
                if let Err(error) = self.spawn() {
                    last_error = error;
                    continue;
                }
            }
            self.next_id += 1;
            let id = self.next_id;
            let mut payload = if extra.is_object() { extra.clone() } else { json!({}) };
            if let Some(map) = payload.as_object_mut() {
                map.insert("id".into(), json!(id));
                map.insert("cmd".into(), json!(cmd));
            }
            let line = serde_json::to_string(&payload)
                .map_err(|error| format!("could not encode request: {error}"))?;
            match self.exchange(&line, id, emit) {
                Ok(response) => return Ok(response),
                Err(error) => {
                    last_error = error;
                    self.reset();
                }
            }
        }
        Err(last_error)
    }
}
