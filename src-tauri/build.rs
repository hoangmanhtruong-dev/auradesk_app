fn main() {
    // Key/endpoint thời tiết thương mại được nhúng lúc build (option_env!) → build lại khi đổi giá trị.
    println!("cargo:rerun-if-env-changed=AURADESK_WEATHER_API_KEY");
    println!("cargo:rerun-if-env-changed=AURADESK_WEATHER_API_BASE");
    tauri_build::build()
}
