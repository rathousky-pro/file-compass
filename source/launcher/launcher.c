#define UNICODE
#include <windows.h>
#include "setup.h"
static WCHAR root[32768], path[32768], cmd[32768], sys[MAX_PATH];
static BOOL installed(void) {
    DWORD size=sizeof(root);
    if(RegGetValueW(HKEY_LOCAL_MACHINE,L"SOFTWARE\\dotnet\\Setup\\InstalledVersions\\x64",L"InstallLocation",RRF_RT_REG_SZ,NULL,root,&size)) {
        if(!GetEnvironmentVariableW(L"ProgramFiles",root,MAX_PATH)) return FALSE;
        else lstrcatW(root,L"\\dotnet");
    }
    if(lstrlenW(root)>MAX_PATH-100) return FALSE;
    lstrcatW(root,L"\\shared\\Microsoft.WindowsDesktop.App\\");
    lstrcpyW(path,root); lstrcatW(path,L"10.0.*");
    WIN32_FIND_DATAW data;
    HANDLE h=FindFirstFileW(path,&data);
    if(h==INVALID_HANDLE_VALUE) return FALSE;
    BOOL ok=FALSE;
    do {
        WCHAR *p=data.cFileName+5;
        if(!*p) continue;
        while(*p>=L'0' && *p<=L'9') ++p;
        if(*p) continue;
        lstrcpyW(path,root); lstrcatW(path,data.cFileName); lstrcatW(path,L"\\PresentationFramework.dll");
        if(GetFileAttributesW(path)!=INVALID_FILE_ATTRIBUTES){ok=TRUE;break;}
    } while(FindNextFileW(h,&data));
    FindClose(h);return ok;
}
static DWORD run(WCHAR *exe,WCHAR *args,BOOL wait) {
    STARTUPINFOW si={0}; PROCESS_INFORMATION pi={0}; si.cb=sizeof(si);
    if(!CreateProcessW(exe,args,NULL,NULL,FALSE,0,NULL,NULL,&si,&pi)) return 1;
    CloseHandle(pi.hThread);
    DWORD code=0;
    if(wait){WaitForSingleObject(pi.hProcess,INFINITE);GetExitCodeProcess(pi.hProcess,&code);}
    CloseHandle(pi.hProcess);return code;
}
void WinMainCRTStartup(void) {
    BOOL cs=PRIMARYLANGID(GetUserDefaultUILanguage())==LANG_CZECH;
    BOOL present=installed();
    if(!present || FORCE_SETUP){
        if(MessageBoxW(NULL, FORCE_SETUP ?
            L"Test instalace .NET 10 Desktop Runtime x64\n\nStáhnout z webu Microsoftu a nainstalovat nebo opravit runtime? Poté se spustí File Compass." :
            cs ? L"File Compass vyžaduje .NET 10 Desktop Runtime x64. Stáhnout a nainstalovat z webu Microsoftu?" :
            L"File Compass requires .NET 10 Desktop Runtime x64. Download and install it from Microsoft?",
            L"File Compass",MB_YESNO|MB_ICONQUESTION)!=IDYES) ExitProcess(1223);
        GetSystemDirectoryW(sys,MAX_PATH);
        lstrcatW(sys,L"\\WindowsPowerShell\\v1.0\\powershell.exe");
        lstrcpyW(cmd,L"powershell.exe -NoProfile -EncodedCommand " SETUP);
        DWORD result=run(sys,cmd,TRUE);
        if(result==2) ExitProcess(2);
        if(result || !installed()){
            MessageBoxW(NULL,cs?L"Instalace nebyla dokončena. Zkontrolujte připojení nebo nainstalujte .NET 10 Desktop Runtime x64 ručně.":L"Setup did not complete. Check your connection or install .NET 10 Desktop Runtime x64 manually.",L"File Compass",MB_ICONERROR);
            ExitProcess(1);
        }
    }
    DWORD n=GetModuleFileNameW(NULL,path,32768);
    if(!n || n>32700) ExitProcess(1);
    while(n && path[n-1]!=L'\\') --n;
    lstrcpyW(path+n,L"libraries\\app\\File Compass.exe");
    if(run(path,GetCommandLineW(),FALSE)){
        MessageBoxW(NULL,cs?L"Nelze spustit File Compass. Rozbalte celý ZIP.":L"Cannot start File Compass. Extract the entire ZIP.",L"File Compass",MB_ICONERROR);
        ExitProcess(1);
    }
    ExitProcess(0);
}
