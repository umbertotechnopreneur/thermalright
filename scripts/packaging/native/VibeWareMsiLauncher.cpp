/* VBWR B
 * VibeKit native per-user MSI launcher. Copyright (c) 2026 Umberto Giacobbi.
 * SPDX-License-Identifier: MIT
 * This launcher runs one embedded, already-signed MSI; it has no runtime
 * dependency chain and does not install prerequisites.
 * VBWR E */
#define UNICODE
#define _UNICODE
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <commctrl.h>
#include <msi.h>
#include <msiquery.h>
#include <shobjidl.h>
#include <shlobj.h>
#include <knownfolders.h>
#include <shellapi.h>
#include <atomic>
#include <string>
#include <vector>

namespace {
constexpr UINT kProgressMessage = WM_APP + 1;
constexpr UINT kStatusMessage = WM_APP + 2;
constexpr UINT kDoneMessage = WM_APP + 3;
constexpr int kCancelId = 1001;
constexpr int kLinksId = 1002;
constexpr int kPayloadId = 101;
constexpr int kIconId = 102;
constexpr int kProductString = 103;
constexpr int kVersionString = 104;
constexpr int kProductUrlString = 105;
constexpr int kManifestoUrlString = 106;
constexpr int kSupportUrlString = 107;
constexpr int kItalianTransformString = 108;
constexpr int kShortcutString = 109;

HWND g_window{}, g_status{}, g_progress{}, g_button{}, g_launchCheckbox{};
HWND g_iconControl{};
HICON g_icon{};
HFONT g_font{}, g_headingFont{};
UINT g_dpi{96};
struct Layout { HWND window; int x, y, width, height; bool heading; };
std::vector<Layout> g_layout;
ITaskbarList3* g_taskbar{};
std::atomic_bool g_cancel{false};
std::atomic_bool g_done{false};
bool g_italian{};
bool g_hasItalianTransform{};
bool g_installSucceeded{};
bool g_marquee{true};
int g_total{}, g_position{};
int g_actionIncrement{};
bool g_backward{};
bool g_installProgress{};

const wchar_t* Tr(const wchar_t* en, const wchar_t* it) { return g_italian ? it : en; }
int Scale(int value) { return MulDiv(value, static_cast<int>(g_dpi), 96); }

void ApplyDpi(HWND window) {
    HFONT normal = CreateFontW(-MulDiv(11, static_cast<int>(g_dpi), 72), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE,
        DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    HFONT heading = CreateFontW(-MulDiv(17, static_cast<int>(g_dpi), 72), 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE,
        DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Segoe UI");
    if (!normal || !heading) {
        if (normal) DeleteObject(normal);
        if (heading) DeleteObject(heading);
        return;
    }
    const HFONT previous = g_font, previousHeading = g_headingFont;
    g_font = normal; g_headingFont = heading;
    for (const auto& item : g_layout) {
        MoveWindow(item.window, Scale(item.x), Scale(item.y), Scale(item.width), Scale(item.height), TRUE);
        SendMessageW(item.window, WM_SETFONT, reinterpret_cast<WPARAM>(item.heading ? g_headingFont : g_font), TRUE);
    }
    if (previous) DeleteObject(previous);
    if (previousHeading) DeleteObject(previousHeading);
    if (g_iconControl) {
        HICON replacement = static_cast<HICON>(LoadImageW(GetModuleHandleW(nullptr), MAKEINTRESOURCEW(kIconId), IMAGE_ICON, Scale(48), Scale(48), LR_DEFAULTCOLOR));
        if (replacement) {
            SendMessageW(g_iconControl, STM_SETICON, reinterpret_cast<WPARAM>(replacement), 0);
            if (g_icon) DestroyIcon(g_icon);
            g_icon = replacement;
        }
    }
    InvalidateRect(window, nullptr, TRUE);
}

std::wstring ResourceString(unsigned id) {
    wchar_t value[256]{};
    if (!LoadStringW(GetModuleHandleW(nullptr), id, value, 256)) return {};
    return value;
}

void SetProgress(HWND window, int progress) {
    if (progress < 0) {
        if (!g_marquee) {
            SetWindowLongPtrW(g_progress, GWL_STYLE, GetWindowLongPtrW(g_progress, GWL_STYLE) | PBS_MARQUEE);
            g_marquee = true;
        }
        SendMessageW(g_progress, PBM_SETMARQUEE, TRUE, 30);
        if (g_taskbar) g_taskbar->SetProgressState(window, TBPF_INDETERMINATE);
        return;
    }
    if (g_marquee) {
        SendMessageW(g_progress, PBM_SETMARQUEE, FALSE, 0);
        SetWindowLongPtrW(g_progress, GWL_STYLE, GetWindowLongPtrW(g_progress, GWL_STYLE) & ~static_cast<LONG_PTR>(PBS_MARQUEE));
        SendMessageW(g_progress, PBM_SETRANGE32, 0, 100);
        g_marquee = false;
    }
    SendMessageW(g_progress, PBM_SETPOS, progress, 0);
    if (g_taskbar) {
        g_taskbar->SetProgressState(window, TBPF_NORMAL);
        g_taskbar->SetProgressValue(window, static_cast<ULONGLONG>(progress), 100);
    }
}

void AdvanceProgress(int value) {
    if (!g_installProgress || value <= 0 || value == MSI_NULL_INTEGER || g_total <= 0) return;
    g_position += g_backward ? -value : value;
    if (g_position < 0) g_position = 0;
    if (g_position > g_total) g_position = g_total;
    const int percent = static_cast<int>((100LL * (g_backward ? g_total - g_position : g_position)) / g_total);
    PostMessageW(g_window, kProgressMessage, static_cast<WPARAM>(percent), 0);
}

int CALLBACK InstallerRecord(void*, UINT type, MSIHANDLE record) {
    const UINT message = type & 0xff000000;
    if (message == INSTALLMESSAGE_PROGRESS) {
        const int kind = MsiRecordGetInteger(record, 1);
        const int value = MsiRecordGetInteger(record, 2);
        if (kind == 0 && value > 0 && value != MSI_NULL_INTEGER) {
            g_total = value;
            g_backward = MsiRecordGetInteger(record, 3) == 1;
            g_position = g_backward ? value : 0;
            g_actionIncrement = 0;
            g_installProgress = MsiRecordGetInteger(record, 4) == 0;
            PostMessageW(g_window, kProgressMessage, g_installProgress ? 0 : static_cast<WPARAM>(-1), 0);
        } else if (kind == 1) {
            g_actionIncrement = MsiRecordGetInteger(record, 3) == 1 && value > 0 && value != MSI_NULL_INTEGER ? value : 0;
        } else if (kind == 2) {
            AdvanceProgress(value);
        } else if (kind == 3 && value > 0 && value != MSI_NULL_INTEGER && g_total > 0) {
            g_total += value;
        }
    } else if (message == INSTALLMESSAGE_ACTIONDATA) {
        AdvanceProgress(g_actionIncrement);
    } else if (message == INSTALLMESSAGE_ACTIONSTART) {
        for (UINT field = 1; field <= 2; ++field) {
            wchar_t action[96]{};
            DWORD length = 96;
            if (MsiRecordGetStringW(record, field, action, &length) != ERROR_SUCCESS) continue;
            if ((lstrcmpW(action, L"InstallFiles") == 0 || lstrcmpW(action, L"InstallInitialize") == 0) && g_installProgress)
                PostMessageW(g_window, kStatusMessage, 1, 0);
            else if (lstrcmpW(action, L"InstallValidate") == 0 || lstrcmpW(action, L"CostInitialize") == 0 ||
                     lstrcmpW(action, L"FileCost") == 0 || lstrcmpW(action, L"CostFinalize") == 0 || lstrcmpW(action, L"AppSearch") == 0)
                PostMessageW(g_window, kStatusMessage, 2, 0);
        }
    }
    return g_cancel.load() ? IDCANCEL : IDOK;
}

bool LaunchInstalledApp() {
    PWSTR programs{};
    if (FAILED(SHGetKnownFolderPath(FOLDERID_Programs, 0, nullptr, &programs))) return false;
    const std::wstring shortcut = std::wstring(programs) + L"\\" + ResourceString(kShortcutString);
    CoTaskMemFree(programs);
    return reinterpret_cast<INT_PTR>(ShellExecuteW(nullptr, L"open", shortcut.c_str(), nullptr, nullptr, SW_SHOWNORMAL)) > 32;
}

bool ExtractMsi(std::wstring& path) {
    wchar_t temp[MAX_PATH + 1]{};
    const DWORD length = GetTempPathW(MAX_PATH, temp);
    if (!length || length >= MAX_PATH) return false;
    GUID guid{};
    if (FAILED(CoCreateGuid(&guid))) return false;
    wchar_t id[40]{};
    if (!StringFromGUID2(guid, id, 40)) return false;
    path = std::wstring(temp) + L"VibeWare-" + id + L".msi";
    HRSRC found = FindResourceW(nullptr, MAKEINTRESOURCEW(kPayloadId), RT_RCDATA);
    if (!found) return false;
    HGLOBAL loaded = LoadResource(nullptr, found);
    const DWORD bytes = SizeofResource(nullptr, found);
    const void* data = loaded ? LockResource(loaded) : nullptr;
    if (!data || !bytes) return false;
    HANDLE output = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_NEW,
                                FILE_ATTRIBUTE_TEMPORARY, nullptr);
    if (output == INVALID_HANDLE_VALUE) return false;
    DWORD written{};
    const bool ok = WriteFile(output, data, bytes, &written, nullptr) && written == bytes;
    CloseHandle(output);
    if (!ok) { DeleteFileW(path.c_str()); path.clear(); }
    return ok;
}

DWORD WINAPI InstallThread(void*) {
    std::wstring path;
    if (!ExtractMsi(path)) { PostMessageW(g_window, kDoneMessage, ERROR_INSTALL_PACKAGE_OPEN_FAILED, 0); return 0; }
    PostMessageW(g_window, kStatusMessage, 2, 0);
    INSTALLUI_HANDLER_RECORD previous{};
    const UINT registration = MsiSetExternalUIRecord(InstallerRecord,
        INSTALLLOGMODE_PROGRESS | INSTALLLOGMODE_ACTIONSTART | INSTALLLOGMODE_ACTIONDATA | INSTALLLOGMODE_ERROR | INSTALLLOGMODE_FATALEXIT,
        nullptr, &previous);
    UINT result = registration;
    if (registration == ERROR_SUCCESS) {
        MsiSetInternalUI(INSTALLUILEVEL_NONE, nullptr);
        const wchar_t* properties = (g_italian && g_hasItalianTransform) ? L"REBOOT=ReallySuppress TRANSFORMS=:1040" : L"REBOOT=ReallySuppress";
        result = MsiInstallProductW(path.c_str(), properties);
        MsiSetExternalUIRecord(previous, 0, nullptr, nullptr);
    }
    DeleteFileW(path.c_str());
    PostMessageW(g_window, kDoneMessage, result, 0);
    return 0;
}

LRESULT CALLBACK WindowProc(HWND window, UINT message, WPARAM wparam, LPARAM lparam) {
    switch (message) {
    case WM_CTLCOLORSTATIC:
        SetBkMode(reinterpret_cast<HDC>(wparam), TRANSPARENT);
        SetTextColor(reinterpret_cast<HDC>(wparam), GetSysColor(COLOR_BTNTEXT));
        return reinterpret_cast<LRESULT>(GetSysColorBrush(COLOR_BTNFACE));
    case WM_DPICHANGED: {
        g_dpi = HIWORD(wparam);
        const auto bounds = reinterpret_cast<RECT*>(lparam);
        SetWindowPos(window, nullptr, bounds->left, bounds->top, bounds->right - bounds->left,
            bounds->bottom - bounds->top, SWP_NOZORDER | SWP_NOACTIVATE);
        ApplyDpi(window);
        return 0;
    }
    case WM_COMMAND:
        if (LOWORD(wparam) == kCancelId) {
            if (g_done.load()) {
                if (g_installSucceeded && SendMessageW(g_launchCheckbox, BM_GETCHECK, 0, 0) == BST_CHECKED && !LaunchInstalledApp()) {
                    SetWindowTextW(g_status, Tr(L"Could not launch the app. Open it from Start.", L"Impossibile avviare il programma. Aprilo dal menu Start."));
                    SendMessageW(g_launchCheckbox, BM_SETCHECK, BST_UNCHECKED, 0);
                    return 0;
                }
                DestroyWindow(window); return 0;
            }
            g_cancel = true;
            EnableWindow(g_button, FALSE);
            SetWindowTextW(g_status, Tr(L"Cancelling installation…", L"Annullamento installazione…"));
        }
        return 0;
    case WM_NOTIFY: {
        const auto header = reinterpret_cast<NMHDR*>(lparam);
        if (header && header->idFrom == kLinksId && (header->code == NM_CLICK || header->code == NM_RETURN)) {
            const auto link = reinterpret_cast<NMLINK*>(lparam);
            ShellExecuteW(window, L"open", link->item.szUrl, nullptr, nullptr, SW_SHOWNORMAL);
        }
        return 0;
    }
    case kStatusMessage:
        if (!g_cancel.load() && !g_done.load()) SetWindowTextW(g_status,
            wparam == 2 ? Tr(L"Checking requirements…", L"Verifica dei requisiti…") :
                          Tr(L"Installing…", L"Installazione in corso…"));
        return 0;
    case kProgressMessage:
        if (!g_done.load()) SetProgress(window, static_cast<int>(wparam));
        return 0;
    case kDoneMessage: {
        g_done = true;
        const auto result = static_cast<UINT>(wparam);
        SendMessageW(g_progress, PBM_SETMARQUEE, FALSE, 0);
        if (result == ERROR_SUCCESS || result == ERROR_SUCCESS_REBOOT_REQUIRED) {
            g_installSucceeded = true;
            SetProgress(window, 100);
            SetWindowTextW(g_status, result == ERROR_SUCCESS_REBOOT_REQUIRED ?
                Tr(L"Installation complete. Windows needs to restart.", L"Installazione completata. Riavvia Windows.") :
                Tr(L"Installation complete.", L"Installazione completata."));
        } else if (result == ERROR_INSTALL_USEREXIT) {
            if (g_taskbar) g_taskbar->SetProgressState(window, TBPF_NOPROGRESS);
            SetWindowTextW(g_status, Tr(L"Installation cancelled.", L"Installazione annullata."));
        } else {
            if (g_taskbar) g_taskbar->SetProgressState(window, TBPF_ERROR);
            const std::wstring text = std::wstring(Tr(L"Installation failed. Windows Installer error ", L"Installazione non riuscita. Errore Windows Installer ")) + std::to_wstring(result) + L".";
            SetWindowTextW(g_status, text.c_str());
        }
        if (g_installSucceeded) {
            SendMessageW(g_launchCheckbox, BM_SETCHECK, g_cancel.load() ? BST_UNCHECKED : BST_CHECKED, 0);
            ShowWindow(g_launchCheckbox, SW_SHOW);
            SetWindowTextW(g_button, Tr(L"Finish", L"Fine"));
        } else {
            SetWindowTextW(g_button, Tr(L"Close", L"Chiudi"));
        }
        EnableWindow(g_button, TRUE);
        return 0;
    }
    case WM_CLOSE:
        if (g_done.load()) DestroyWindow(window);
        else SendMessageW(window, WM_COMMAND, kCancelId, 0);
        return 0;
    case WM_DESTROY:
        if (g_taskbar) { g_taskbar->SetProgressState(window, TBPF_NOPROGRESS); g_taskbar->Release(); g_taskbar = nullptr; }
        if (g_icon) { DestroyIcon(g_icon); g_icon = nullptr; }
        if (g_font) { DeleteObject(g_font); g_font = nullptr; }
        if (g_headingFont) { DeleteObject(g_headingFont); g_headingFont = nullptr; }
        PostQuitMessage(0);
        return 0;
    default: return DefWindowProcW(window, message, wparam, lparam);
    }
}

HWND AddControl(HWND parent, const wchar_t* cls, const wchar_t* text, DWORD style,
                int x, int y, int width, int height, int id = 0, bool heading = false) {
    HWND control = CreateWindowExW(0, cls, text, WS_CHILD | WS_VISIBLE | style,
        Scale(x), Scale(y), Scale(width), Scale(height), parent, reinterpret_cast<HMENU>(static_cast<INT_PTR>(id)), GetModuleHandleW(nullptr), nullptr);
    if (control) g_layout.push_back({control, x, y, width, height, heading});
    return control;
}
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR, int show) {
    g_italian = PRIMARYLANGID(GetUserDefaultUILanguage()) == LANG_ITALIAN;
    const HRESULT com = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    g_hasItalianTransform = ResourceString(kItalianTransformString) == L"1";
    int argc{};
    PWSTR* argv = CommandLineToArgvW(GetCommandLineW(), &argc);
    bool quiet = false;
    bool invalid = false;
    if (argv) {
        for (int index = 1; index < argc; ++index) {
            if (_wcsicmp(argv[index], L"/quiet") == 0 || _wcsicmp(argv[index], L"/silent") == 0) quiet = true;
            else invalid = true;
        }
        LocalFree(argv);
    }
    if (invalid) { if (SUCCEEDED(com)) CoUninitialize(); return ERROR_INVALID_PARAMETER; }
    if (quiet) {
        std::wstring path;
        if (!ExtractMsi(path)) { if (SUCCEEDED(com)) CoUninitialize(); return ERROR_INSTALL_PACKAGE_OPEN_FAILED; }
        MsiSetInternalUI(INSTALLUILEVEL_NONE, nullptr);
        const wchar_t* properties = (g_italian && g_hasItalianTransform) ? L"REBOOT=ReallySuppress TRANSFORMS=:1040" : L"REBOOT=ReallySuppress";
        const UINT result = MsiInstallProductW(path.c_str(), properties);
        DeleteFileW(path.c_str());
        if (SUCCEEDED(com)) CoUninitialize();
        return static_cast<int>(result);
    }
    INITCOMMONCONTROLSEX controls{sizeof(controls), ICC_PROGRESS_CLASS | ICC_LINK_CLASS};
    InitCommonControlsEx(&controls);
    WNDCLASSEXW cls{sizeof(cls)};
    cls.hInstance = instance; cls.lpfnWndProc = WindowProc; cls.lpszClassName = L"VibeWareMsiLauncher";
    cls.hCursor = LoadCursorW(nullptr, IDC_ARROW); cls.hIcon = LoadIconW(instance, MAKEINTRESOURCEW(kIconId));
    cls.hbrBackground = reinterpret_cast<HBRUSH>(COLOR_BTNFACE + 1);
    if (!RegisterClassExW(&cls)) return 1;
    const auto product = ResourceString(kProductString);
    const auto version = ResourceString(kVersionString);
    if (product.empty() || version.empty()) return 1;
    g_dpi = GetDpiForSystem();
    if (!g_dpi) g_dpi = 96;
    g_window = CreateWindowExW(0, cls.lpszClassName, (product + L" Setup").c_str(),
        WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX, CW_USEDEFAULT, CW_USEDEFAULT, Scale(620), Scale(320),
        nullptr, nullptr, instance, nullptr);
    if (!g_window) return 1;
    g_iconControl = AddControl(g_window, L"STATIC", L"", SS_ICON, 24, 25, 52, 52);
    AddControl(g_window, L"STATIC", product.c_str(), 0, 92, 24, 480, 30, 0, true);
    const std::wstring detail = std::wstring(Tr(L"Version ", L"Versione ")) + version +
        Tr(L" · Per-user installation", L" · Installazione per utente");
    AddControl(g_window, L"STATIC", detail.c_str(), 0, 92, 54, 480, 23);
    const auto links = L"<a href=\"" + ResourceString(kProductUrlString) + L"\">" +
        Tr(L"Product home", L"Sito del prodotto") + L"</a>  ·  <a href=\"" +
        ResourceString(kManifestoUrlString) + L"\">VibeWare</a>  ·  <a href=\"" +
        ResourceString(kSupportUrlString) + L"\">" + Tr(L"Support", L"Assistenza") + L"</a>";
    AddControl(g_window, WC_LINK, links.c_str(), WS_TABSTOP, 92, 91, 480, 28, kLinksId);
    g_status = AddControl(g_window, L"STATIC", Tr(L"Preparing installation…", L"Preparazione dell’installazione…"), 0, 24, 158, 555, 22);
    g_progress = AddControl(g_window, PROGRESS_CLASSW, L"", PBS_MARQUEE, 24, 190, 555, 16);
    SendMessageW(g_progress, PBM_SETRANGE32, 0, 100);
    g_button = AddControl(g_window, L"BUTTON", Tr(L"Cancel", L"Annulla"), WS_TABSTOP | BS_PUSHBUTTON, 475, 230, 104, 28, kCancelId);
    g_launchCheckbox = AddControl(g_window, L"BUTTON", Tr(L"Launch the program", L"Avvia il programma"), WS_TABSTOP | BS_AUTOCHECKBOX, 24, 232, 420, 23);
    ShowWindow(g_launchCheckbox, SW_HIDE);
    g_dpi = GetDpiForWindow(g_window);
    if (!g_dpi) g_dpi = 96;
    ApplyDpi(g_window);
    if (SUCCEEDED(CoCreateInstance(CLSID_TaskbarList, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&g_taskbar)))) g_taskbar->HrInit();
    ShowWindow(g_window, show); UpdateWindow(g_window); SetProgress(g_window, -1);
    HANDLE worker = CreateThread(nullptr, 0, InstallThread, nullptr, 0, nullptr);
    if (worker) CloseHandle(worker); else PostMessageW(g_window, kDoneMessage, ERROR_NOT_ENOUGH_MEMORY, 0);
    MSG msg{};
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (!IsDialogMessageW(g_window, &msg)) { TranslateMessage(&msg); DispatchMessageW(&msg); }
    }
    if (SUCCEEDED(com)) CoUninitialize();
    return 0;
}
