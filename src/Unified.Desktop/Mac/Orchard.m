#import <Cocoa/Cocoa.h>
#import <WebKit/WebKit.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>

typedef void (*Receiver)(const char *);
static Receiver receive;
static NSWindow *window;
static WKWebView *view;
static BOOL playing, checking;
static int result;
static NSString *page;
static void onMain(void (^block)(void)) {
    if (NSThread.isMainThread) block();
    else dispatch_sync(dispatch_get_main_queue(), block);
}
@interface Orchard : NSObject <NSWindowDelegate, WKNavigationDelegate, WKUIDelegate, WKScriptMessageHandler, NSApplicationDelegate>
@end
@implementation Orchard
- (void)applicationDidFinishLaunching:(NSNotification *)note {
    NSMenu *menu=[NSMenu new];
    NSMenuItem *app=[menu addItemWithTitle:@"" action:nil keyEquivalent:@""];
    NSMenu *commands=[[NSMenu alloc] initWithTitle:@"Stardew Unified"];
    [commands addItemWithTitle:@"Quit Stardew Unified" action:@selector(terminate:) keyEquivalent:@"q"];
    app.submenu=commands;
    NSMenuItem *editItem=[menu addItemWithTitle:@"Edit" action:nil keyEquivalent:@""];
    NSMenu *edit=[[NSMenu alloc] initWithTitle:@"Edit"];
    [edit addItemWithTitle:@"Undo" action:@selector(undo:) keyEquivalent:@"z"];
    [edit addItemWithTitle:@"Cut" action:@selector(cut:) keyEquivalent:@"x"];
    [edit addItemWithTitle:@"Copy" action:@selector(copy:) keyEquivalent:@"c"];
    [edit addItemWithTitle:@"Paste" action:@selector(paste:) keyEquivalent:@"v"];
    [edit addItemWithTitle:@"Select All" action:@selector(selectAll:) keyEquivalent:@"a"];
    editItem.submenu=edit;
    NSApp.mainMenu=menu;
    NSRect visible=NSScreen.mainScreen.visibleFrame;
    CGFloat width=floor(MIN(1240,MIN(visible.size.width*.92,visible.size.height*1.42)));
    if(width<660)width=800;
    window=[[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,width,floor(width*9/16))
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskMiniaturizable|NSWindowStyleMaskResizable
        backing:NSBackingStoreBuffered defer:NO];
    window.title=@"Stardew Unified · Community";
    window.releasedWhenClosed=NO;
    window.delegate=self;
    window.minSize=NSMakeSize(660,405);
    window.collectionBehavior=NSWindowCollectionBehaviorFullScreenPrimary;
    window.backgroundColor=[NSColor colorWithSRGBRed:.13 green:.28 blue:.3 alpha:1];
    WKWebViewConfiguration *config=[WKWebViewConfiguration new];
    config.websiteDataStore=WKWebsiteDataStore.nonPersistentDataStore;
    config.preferences.javaScriptCanOpenWindowsAutomatically=NO;
    // The local launcher owns music playback. Navigations stay restricted to its inline document.
    config.mediaTypesRequiringUserActionForPlayback=WKAudiovisualMediaTypeNone;
    [config.userContentController addScriptMessageHandler:self name:@"unified"];
    view=[[WKWebView alloc] initWithFrame:window.contentView.bounds configuration:config];
    view.navigationDelegate=self;
    view.UIDelegate=self;
    view.allowsMagnification=NO;
    view.allowsBackForwardNavigationGestures=NO;
    view.autoresizingMask=NSViewWidthSizable|NSViewHeightSizable;
    window.contentView=view;
    [window center];
    [window makeKeyAndOrderFront:nil];
    [NSApp activateIgnoringOtherApps:YES];
    [view loadHTMLString:page baseURL:nil];
    if(checking)dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 35*NSEC_PER_SEC),dispatch_get_main_queue(),^{exit(42);});
}
- (void)webView:(WKWebView *)sender decidePolicyForNavigationAction:(WKNavigationAction *)action decisionHandler:(void (^)(WKNavigationActionPolicy))reply {
    BOOL local=action.targetFrame.mainFrame && [action.request.URL.absoluteString isEqualToString:@"about:blank"]
        && action.navigationType==WKNavigationTypeOther;
    reply(local?WKNavigationActionPolicyAllow:WKNavigationActionPolicyCancel);
}
- (void)webView:(WKWebView *)sender runOpenPanelWithParameters:(WKOpenPanelParameters *)params initiatedByFrame:(WKFrameInfo *)frame completionHandler:(void (^)(NSArray<NSURL *> *))reply {
    if(!frame.mainFrame||playing||checking){ reply(nil);return; }
    NSOpenPanel *p=NSOpenPanel.openPanel;
    p.canChooseDirectories=NO;
    p.allowsMultipleSelection=NO;
    p.allowedContentTypes=@[UTTypeZIP];
    [p beginSheetModalForWindow:window completionHandler:^(NSModalResponse r){reply(r==NSModalResponseOK?p.URLs:nil);}];
}
- (void)userContentController:(WKUserContentController *)c didReceiveScriptMessage:(WKScriptMessage *)m {
    if (m.webView!=view || !m.frameInfo.mainFrame || ![m.body isKindOfClass:NSString.class] ||
        [m.body length]>204800 || !receive || checking || playing) return;
    receive([m.body UTF8String]);
}
- (void)webView:(WKWebView *)sender didFinishNavigation:(WKNavigation *)nav {
    if(!checking){result=0;return;}
    // Real WebKit: ensure the offline Vue page mounts, renders a scene and reacts to a click.
    [view evaluateJavaScript:@"(()=>{const c=document.querySelector('.scene canvas');"
        "const b=document.querySelector('header .actions button:last-child');"
        "if(!c || !b || c.width<1)return false;b.click();return true})()"
        completionHandler:^(id ok,NSError *e) {
        if(e||![ok boolValue]){exit(43);}
        dispatch_after(dispatch_time(DISPATCH_TIME_NOW, NSEC_PER_SEC),dispatch_get_main_queue(),^{
            [self checkMusicAndDisplay];
        });
    }];
}
- (void)checkMusicAndDisplay {
    // Give the actual launcher decoder time to resolve. A port without an output
    // device can suspend the context even after successful MP3 decoding.
    [view evaluateJavaScript:@"(()=>{const m=document.querySelector('.music-button');"
        "if(!m||!document.querySelector('option[value=retina]')||!document.querySelector('.launcher-tune select')"
        "||document.querySelector('.scene').scrollWidth>innerWidth+2)return 'layout';"
        "return m.dataset.playback})()" completionHandler:^(id state,NSError *err) {
        if(err||![state isKindOfClass:NSString.class])exit(44);
        if([state isEqualToString:@"loading"] || [state isEqualToString:@"paused"]) {
            dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 250*NSEC_PER_MSEC),dispatch_get_main_queue(),^{
                [self checkMusicAndDisplay];
            });
            return;
        }
        printf("WKWebView: launcher, canvas, preferences, Retina and music state=%s\n",[state UTF8String]);
        fflush(stdout);
        exit([state isEqualToString:@"playing"] || [state isEqualToString:@"waiting"] ? 0 : 45);
    }];
}
- (void)webViewWebContentProcessDidTerminate:(WKWebView *)v {
    if(checking)exit(45);
    if(!playing)[v loadHTMLString:page baseURL:nil];
}
- (BOOL)windowShouldClose:(NSWindow *)sender {return !playing;}
- (NSApplicationTerminateReply)applicationShouldTerminate:(NSApplication *)s {return playing?NSTerminateCancel:NSTerminateNow;}
- (BOOL)applicationShouldTerminateAfterLastWindowClosed:(NSApplication *)sender{return YES;}
@end

int su_run(const char *html,Receiver handler,int test) {
    @autoreleasepool {
        receive=handler;
        page=[NSString stringWithUTF8String:html];
        checking=test!=0;
        result=1;
        NSApplication *app=NSApplication.sharedApplication;
        [app setActivationPolicy:NSApplicationActivationPolicyRegular];
        __attribute__((objc_precise_lifetime)) Orchard *delegate=[Orchard new];
        app.delegate=delegate;
        [app run];
        receive=NULL;
        return result;
    }
}
void su_eval(const char *script){
    @autoreleasepool{
        NSString *s=[NSString stringWithUTF8String:script];
        dispatch_async(dispatch_get_main_queue(),^{[view evaluateJavaScript:s completionHandler:nil];});
    }
}
void su_playing(int active){
    dispatch_async(dispatch_get_main_queue(),^{
        playing=active!=0;
        if(playing)[window orderOut:nil];
        else{[window makeKeyAndOrderFront:nil];[NSApp activateIgnoringOtherApps:YES];}
    });
}
char *su_choose(int folder){
    @autoreleasepool{
        __block char *path=NULL;
        onMain(^{
            NSOpenPanel *p=NSOpenPanel.openPanel;
            p.canChooseDirectories=folder!=0;
            p.canChooseFiles=YES;
            p.allowsMultipleSelection=NO;
            p.allowedContentTypes=folder?@[UTTypeApplicationBundle,UTTypeFolder]:@[UTTypeJSON];
            if([p runModal]==NSModalResponseOK) path=strdup(p.URL.fileSystemRepresentation);
        });
        return path;
    }
}
void su_free(char *text){free(text);}
void su_error(const char *msg){
    @autoreleasepool{
        NSString *text=[NSString stringWithUTF8String:msg];
        onMain(^{
            [NSApplication sharedApplication];
            NSAlert *alert=[NSAlert new];
            alert.messageText=@"Stardew Unified";
            alert.informativeText=text;
            [alert runModal];
        });
    }
}
