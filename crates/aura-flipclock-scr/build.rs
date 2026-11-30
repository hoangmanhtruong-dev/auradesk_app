fn main() {
    // Windows nhận diện file `.scr` như một PE executable, nên ta build ra
    // `AuraFlipClock.exe` rồi đổi tên/copy thành `.scr` bằng
    // `scripts/build-scr.ps1`.
    println!("cargo:rerun-if-changed=src/main.rs");
    println!("cargo:rerun-if-changed=build.rs");
}