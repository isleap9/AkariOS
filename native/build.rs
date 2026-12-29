use std::path::{Path, PathBuf};
use std::process::Command;

fn find_rc() -> Option<PathBuf> {
    let kits = std::env::var_os("ProgramFiles(x86)")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from("C:\\Program Files (x86)"));
    let bin = kits.join("Windows Kits").join("10").join("bin");
    let mut versions: Vec<PathBuf> = std::fs::read_dir(&bin)
        .ok()?
        .flatten()
        .map(|e| e.path())
        .filter(|p| p.is_dir())
        .collect();
    versions.sort();
    versions.reverse();
    for version in versions {
        for arch in ["x64", "x86"] {
            let rc = version.join(arch).join("rc.exe");
            if rc.is_file() {
                return Some(rc);
            }
        }
    }
    None
}


fn walk_src(dir: &Path, base: &Path, files: &mut Vec<(String, PathBuf)>) {
    if let Ok(entries) = std::fs::read_dir(dir) {
        for entry in entries.flatten() {
            let p = entry.path();
            if p.is_dir() {
                walk_src(&p, base, files);
            } else if p.is_file() {
                if let Ok(rel) = p.strip_prefix(base) {
                    let rel = rel.to_string_lossy().replace('\\', "/");
                    files.push((rel, p));
                }
            }
        }
    }
}

fn build_ps_bundle(manifest_dir: &Path, out_dir: &Path) {
    let src = manifest_dir.parent().map(|p| p.join("src")).unwrap_or_else(|| manifest_dir.join("src"));
    println!("cargo:rerun-if-changed={}", src.display());
    let mut files = Vec::new();
    walk_src(&src, &src, &mut files);
    files.sort_by(|a, b| a.0.cmp(&b.0));
    let mut data: Vec<u8> = Vec::new();
    for (rel, path) in &files {
        let bytes = std::fs::read(path).unwrap_or_default();
        data.extend_from_slice(&(rel.len() as u32).to_le_bytes());
        data.extend_from_slice(rel.as_bytes());
        data.extend_from_slice(&(bytes.len() as u64).to_le_bytes());
        data.extend_from_slice(&bytes);
    }
    data.extend_from_slice(&0u32.to_le_bytes());
    let bundle = out_dir.join("akari_src.bin");
    std::fs::write(&bundle, data).expect("write ps bundle");
    println!("cargo:rerun-if-changed={}", bundle.display());
}

fn main() {
    println!("cargo:rerun-if-changed=akarios.rc");
    println!("cargo:rerun-if-changed=akarios.manifest");
    let manifest_dir = PathBuf::from(std::env::var("CARGO_MANIFEST_DIR").unwrap());
    let out_dir = PathBuf::from(std::env::var("OUT_DIR").unwrap());
    build_ps_bundle(&manifest_dir, &out_dir);
    let res = out_dir.join("akarios.res");
    if let Some(rc) = find_rc() {
        let status = Command::new(&rc)
            .arg("/nologo")
            .arg("/fo")
            .arg(&res)
            .arg(Path::new(&manifest_dir).join("akarios.rc"))
            .status();
        if let Ok(status) = status {
            if status.success() {
                println!("cargo:rustc-link-arg-bins=/MANIFEST:NO");
                println!("cargo:rustc-link-arg-bins={}", res.display());
            }
        }
    }
}
