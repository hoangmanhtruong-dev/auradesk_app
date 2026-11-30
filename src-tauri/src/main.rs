#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use tauri::{Manager, PhysicalPosition, PhysicalSize, WebviewWindow};
use tauri::tray::{MouseButton, MouseButtonState, TrayIconBuilder, TrayIconEvent};

mod commands;
mod logging;
mod main_window;
mod state;

use commands::{app, settings, geo, theme_schedule, catalog, preset, theme, wallpaper, cursor, folder, weather, cloud, store, media, island, workstation, chameleon, sounds, lockscreen, smart_context, widgets, aurapack, mutation};
use state::AppState;

fn fit_main_window_to_work_area(window: &WebviewWindow) -> tauri::Result<()> {
    let Some(monitor) = window.current_monitor()?.or(window.primary_monitor()?) else {
        return Ok(());
    };
    let work = monitor.work_area();
    let outer = window.outer_size()?;
    let position = window.outer_position()?;
    let fits = position.x >= work.position.x
        && position.y >= work.position.y
        && position.x + outer.width as i32 <= work.position.x + work.size.width as i32
        && position.y + outer.height as i32 <= work.position.y + work.size.height as i32;
    if fits {
        return Ok(());
    }

    let frame = window.inner_size()?;
    let width = outer.width.min(work.size.width);
    let height = outer.height.min(work.size.height);
    if width != outer.width || height != outer.height {
        window.set_size(PhysicalSize::new(
            width.saturating_sub(outer.width.saturating_sub(frame.width)).max(1),
            height.saturating_sub(outer.height.saturating_sub(frame.height)).max(1),
        ))?;
    }
    window.set_position(PhysicalPosition::new(
        work.position.x + ((work.size.width - width) / 2) as i32,
        work.position.y + ((work.size.height - height) / 2) as i32,
    ))
}

fn main() {
    logging::init_logging();
    tracing::info!("Khởi động AuraDesk v{}", env!("CARGO_PKG_VERSION"));

    tauri::Builder::default()
        .manage(commands::omni_widgets::OmniWidgets::default())
        .manage(AppState::new().expect("failed to init AppState"))
        .on_page_load(|webview, payload| {
            if webview.label() != "main" || payload.event() != tauri::webview::PageLoadEvent::Finished {
                return;
            }
            if let Some(main) = webview.app_handle().get_webview_window("main") {
                if let Ok(visible) = main.is_visible() {
                    let _ = main_window::set_document_visible(&main, visible);
                }
            }
        })
        .on_window_event(|window, event| {
            // Đóng cửa sổ chính sẽ ẩn xuống khay hệ thống (khớp README & Chính sách quyền riêng tư);
            // chỉ thoát hoàn toàn khi người dùng chọn "Thoát ứng dụng" từ khay hệ thống.
            match window.label() {
                "main" => {
                    // Mặc định ẩn xuống khay; người dùng có thể chọn "thoát hẳn" trong Cài đặt.
                    if let tauri::WindowEvent::CloseRequested { api, .. } = event {
                        if settings::current_settings().close_to_tray {
                            api.prevent_close();
                            if let Some(main) = window.app_handle().get_webview_window("main") {
                                let _ = main_window::hide(&main);
                            } else {
                                let _ = window.hide();
                            }
                        } else {
                            window.app_handle().exit(0);
                        }
                    }
                }
                "desktop-widgets" => match event {
                    tauri::WindowEvent::CloseRequested { api, .. } => {
                        api.prevent_close();
                        if let Some(widget) = window.app_handle().get_webview_window("desktop-widgets") {
                            let _ = widgets::set_visibility(&widget, false);
                        }
                        widgets::handle_widgets_window_closed(window.app_handle());
                    }
                    tauri::WindowEvent::Destroyed => {
                        widgets::handle_widgets_window_closed(window.app_handle());
                    }
                    _ => {}
                },
                "island" => match event {
                    tauri::WindowEvent::CloseRequested { api, .. } => {
                        api.prevent_close();
                        let _ = window.hide();
                        island::handle_island_window_closed(window.app_handle());
                    }
                    tauri::WindowEvent::Destroyed => {
                        island::handle_island_window_closed(window.app_handle());
                    }
                    _ => {}
                },
                _ => {}
            }
        })
        .setup(|app| {
            // Mở bởi "Khởi động cùng Windows" → chạy nền dưới khay; mở thủ công → hiện và focus cửa sổ chính.
            if let Some(window) = app.get_webview_window("main") {
                if let Err(error) = fit_main_window_to_work_area(&window) {
                    tracing::warn!("Không thể chỉnh kích thước cửa sổ chính theo màn hình: {error}");
                }
                if settings::launched_by_startup_task() {
                    let _ = main_window::hide(&window);
                } else {
                    let _ = main_window::show(&window);
                }
            }

            // Thiết lập Khay Hệ Thống (System Tray)
            let tray_menu = settings::build_tray_menu(app.handle())?;

            if let Some(icon) = app.default_window_icon() {
                let _tray = TrayIconBuilder::with_id(settings::TRAY_ID)
                    .icon(icon.clone())
                    .tooltip("AuraDesk - Desktop Studio")
                    .menu(&tray_menu)
                    .show_menu_on_left_click(false)
                    .on_menu_event(|app, event| {
                        match event.id.as_ref() {
                            "show" => {
                                if let Some(w) = app.get_webview_window("main") {
                                    let _ = main_window::show(&w);
                                }
                            }
                            "light" | "dark" => {
                                let app_handle = app.clone();
                                let want_light = event.id.as_ref() == "light";
                                tauri::async_runtime::spawn(async move {
                                    let state = app_handle.state::<AppState>();
                                    let target = if want_light {
                                        aura_win32::theme::AppTheme::Light
                                    } else {
                                        aura_win32::theme::AppTheme::Dark
                                    };
                                    if let Err(err) = mutation::apply_app_theme_on(&state, target).await {
                                        tracing::warn!("Tray: {err}");
                                    }
                                });
                            }
                            "undo" => {
                                let app_handle = app.clone();
                                tauri::async_runtime::spawn(async move {
                                    let state = app_handle.state::<AppState>();
                                    match app::undo_apply_internal(&app_handle, state.inner()).await {
                                        Ok(report) if report.success => {}
                                        Ok(report) => tracing::warn!(
                                            "Tray Undo hoàn tất một phần: {:?}",
                                            report.failed_items
                                        ),
                                        Err(err) => tracing::warn!("Tray Undo thất bại: {err}"),
                                    }
                                });
                            }
                            "revert" => {
                                let app_handle = app.clone();
                                tauri::async_runtime::spawn(async move {
                                    let state = app_handle.state::<AppState>();
                                    match app::panic_revert_internal(state.inner()).await {
                                        Ok(report) if report.success => {}
                                        Ok(report) => tracing::warn!(
                                            "Tray Panic Revert hoàn tất một phần: {:?}",
                                            report.failed_items
                                        ),
                                        Err(err) => {
                                            tracing::warn!("Tray Panic Revert thất bại: {err}")
                                        }
                                    }
                                });
                            }
                            "quit" => {
                                app.exit(0);
                            }
                            _ => {}
                        }
                    })
                    .on_tray_icon_event(|tray, event| {
                        if let TrayIconEvent::Click { button: MouseButton::Left, button_state: MouseButtonState::Up, .. } = event {
                            let app = tray.app_handle();
                            if let Some(w) = app.get_webview_window("main") {
                                let _ = main_window::show(&w);
                            }
                        }
                    })
                    .build(app)?;
            }

            // Khởi chạy hệ thống Tự động hóa Ngữ cảnh (WinEventHook, Game Mode, Smart OLED Care)
            smart_context::init_smart_context_subsystem(app.handle().clone());
            // Lịch Sáng/Tối (không làm gì khi lịch đang tắt).
            theme_schedule::start(app.handle().clone());
            commands::omni_widgets::restore(app.handle().clone());
            let bento = widgets::load_config();
            if bento.is_enabled {
                if let Err(error) = widgets::set_layer(app.handle(), bento) {
                    tracing::warn!("Bento restore: {error}");
                }
            }

            Ok(())
        })
        .invoke_handler(tauri::generate_handler![
            app::app_init,
            app::app_panic_revert,
            app::app_undo_apply,
            app::app_has_undo,
            commands::automation::automation_status,
            app::app_reset_baseline,
            app::app_pick_image_file,
            settings::settings_get,
            settings::settings_save,
            settings::startup_get_status,
            settings::startup_set_enabled,
            settings::settings_open_folder,
            settings::settings_open_link,
            settings::settings_wipe_user_data,
            catalog::catalog_load,
            catalog::catalog_get_collection,
            catalog::catalog_apply_collection,
            catalog::catalog_apply_single_asset,
            preset::preset_list,
            preset::preset_save_current,
            preset::preset_apply,
            preset::preset_delete,
            theme::theme_set,
            theme::theme_get_mode,
            theme::theme_get_accent,
            theme::theme_set_accent,
            wallpaper::theme_set_wallpaper,
            wallpaper::wallpaper_get_current,
            wallpaper::wallpaper_pick_file,
            wallpaper::wallpaper_set_from_url,
            cursor::cursor_install,
            cursor::cursor_get_keys,
            folder::folder_icon_apply,
            folder::folder_icon_remove,
            folder::folder_pick_directory,
            weather::weather_get_current,
            weather::weather_get_config,
            weather::weather_save_config,
            weather::weather_get_profiles,
            weather::weather_apply_profile,
            weather::weather_sync_now,
            geo::weather_search_cities,
            geo::weather_search_places,
            geo::weather_detect_current_location,
            weather::weather_get_forecast,
            theme_schedule::theme_schedule_status,
            cloud::cloud_get_status,
            cloud::cloud_cache_status,
            cloud::cloud_download,
            cloud::cloud_download_theme,
            cloud::cloud_list_themes,
            cloud::cloud_fetch_manifest,
            cloud::cloud_clear_cache,
            cloud::cloud_delete_cache_entry,
            cloud::cloud_apply_theme_from_cache,
            cloud::cloud_open_cache_dir,
            cloud::cloud_export_upload_package,
            store::store_get_license,
            store::store_purchase,
            store::store_get_pro_offer,
            store::store_check_license,
            store::store_get_add_on_licenses,
            media::media_get_state,
            media::media_control,
            island::island_toggle_floating,
            island::island_resize_floating,
            island::island_is_floating_active,
            island::island_open_main_app,
            workstation::workstation_clipboard_get_history,
            workstation::workstation_clipboard_push,
            workstation::workstation_clipboard_clear,
            workstation::workstation_simulate_paste,
            workstation::workstation_open_file,
            workstation::workstation_reveal_in_explorer,
            workstation::workstation_set_focus_mode,
            chameleon::chameleon_extract_colors,
            chameleon::chameleon_apply_accent,
            sounds::sound_scheme_get_list,
            sounds::sound_scheme_apply,
            sounds::sound_scheme_get_events,
            sounds::sound_scheme_get_preview_data,
            lockscreen::lockscreen_set_image,
            lockscreen::lockscreen_sync_with_wallpaper,
            lockscreen::lockscreen_get_status,
            smart_context::smart_context_get_config,
            smart_context::smart_context_save_config,
            smart_context::smart_context_get_status,
            smart_context::smart_context_set_oled_icons_hidden,
            widgets::widgets_toggle_desktop_layer,
            widgets::widgets_is_active,
            widgets::widgets_pin_to_bottom,
            commands::omni_widgets::omni_widgets_status,
            commands::omni_widgets::omni_widgets_set,
            widgets::widgets_get_config,
            widgets::widgets_save_config,
            aurapack::aurapack_export,
            aurapack::aurapack_import,
            aurapack::aurapack_apply,
        ])
        .build(tauri::generate_context!())
        .expect("error while building tauri application")
        .run(|app, event| {
            if matches!(event, tauri::RunEvent::Exit) {
                app.state::<commands::omni_widgets::OmniWidgets>().stop();
            }
        });
}
