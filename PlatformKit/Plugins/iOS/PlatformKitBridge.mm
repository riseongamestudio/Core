#import <UIKit/UIKit.h>
#import <AudioToolbox/AudioToolbox.h>
extern "C" void UnitySendMessage(const char*, const char*, const char*);

static UIViewController* RiseOnPlatformKitPresenter(void) {
    UIViewController* presenter = nil;
    for (UIScene* scene in UIApplication.sharedApplication.connectedScenes) {
        if (scene.activationState != UISceneActivationStateForegroundActive && scene.activationState != UISceneActivationStateForegroundInactive) continue;
        if (![scene isKindOfClass:[UIWindowScene class]]) continue;
        for (UIWindow* window in ((UIWindowScene*)scene).windows) if (window.isKeyWindow && window.rootViewController) { presenter = window.rootViewController; break; }
        if (presenter) break;
    }
    if (!presenter) for (UIWindow* window in UIApplication.sharedApplication.windows) if (window.isKeyWindow && window.rootViewController) { presenter = window.rootViewController; break; }
    while (presenter.presentedViewController && !presenter.presentedViewController.isBeingDismissed) presenter = presenter.presentedViewController;
    return presenter;
}

static NSMutableDictionary<NSNumber*, UIAlertController*>* RiseOnPlatformKitAlerts(void) {
    static NSMutableDictionary* alerts;
    if (!alerts) alerts = [[NSMutableDictionary alloc] init];
    return alerts;
}

static void RiseOnPlatformKitLater(dispatch_block_t action) {
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW, 50 * NSEC_PER_MSEC), dispatch_get_main_queue(), action);
}

static void RiseOnPlatformKitWatch(UIAlertController* alert, int requestId, int missing);

// UIKit drops a presentation that starts while another screen is still opening or closing, such as an SDK form, so wait for it.
static void RiseOnPlatformKitPresent(UIAlertController* alert, int requestId) {
    if (RiseOnPlatformKitAlerts()[@(requestId)] != alert) return;
    UIViewController* presenter = RiseOnPlatformKitPresenter();
    if (!presenter) {
        [RiseOnPlatformKitAlerts() removeObjectForKey:@(requestId)];
        NSString* value = [NSString stringWithFormat:@"%d:-1", requestId];
        UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", value.UTF8String);
        return;
    }
    if (presenter.presentedViewController || presenter.isBeingPresented) { RiseOnPlatformKitLater(^{ RiseOnPlatformKitPresent(alert, requestId); }); return; }
    [presenter presentViewController:alert animated:YES completion:^{ RiseOnPlatformKitWatch(alert, requestId, 0); }];
}

// A screen that closes takes the alerts above it with it. The player has not answered yet, so show the alert again.
static void RiseOnPlatformKitWatch(UIAlertController* alert, int requestId, int missing) {
    if (RiseOnPlatformKitAlerts()[@(requestId)] != alert) return;
    missing = alert.presentingViewController ? 0 : missing + 1;
    if (missing > 4) RiseOnPlatformKitPresent(alert, requestId);
    else RiseOnPlatformKitLater(^{ RiseOnPlatformKitWatch(alert, requestId, missing); });
}

static void RiseOnPlatformKitClose(UIAlertController* alert) {
    // Closing a covered alert would close the ones on top of it too, without a result.
    if (alert.isBeingPresented || alert.presentedViewController) { RiseOnPlatformKitLater(^{ RiseOnPlatformKitClose(alert); }); return; }
    if (alert.presentingViewController) [alert.presentingViewController dismissViewControllerAnimated:YES completion:nil];
}

extern "C" void RiseOnPlatformKit_ShowAlert(const char* title, const char* message, const char** labels, const int* styles, const int* enabled, int count, int requestId) {
    NSString* ownedTitle = [NSString stringWithUTF8String:title ?: ""] ?: @"";
    NSString* ownedMessage = [NSString stringWithUTF8String:message ?: ""] ?: @"";
    NSMutableArray<NSString*>* ownedLabels = [NSMutableArray arrayWithCapacity:MAX(0, count)];
    NSMutableArray<NSNumber*>* ownedStyles = [NSMutableArray arrayWithCapacity:MAX(0, count)];
    NSMutableArray<NSNumber*>* ownedEnabled = [NSMutableArray arrayWithCapacity:MAX(0, count)];
    for (int i = 0; i < count; i++) {
        [ownedLabels addObject:([NSString stringWithUTF8String:(labels && labels[i]) ? labels[i] : ""] ?: @"")];
        [ownedStyles addObject:@(styles ? styles[i] : 0)];
        [ownedEnabled addObject:@(enabled ? enabled[i] : 1)];
    }
    dispatch_async(dispatch_get_main_queue(), ^{
        UIAlertController* alert = [UIAlertController alertControllerWithTitle:ownedTitle message:ownedMessage preferredStyle:UIAlertControllerStyleAlert];
        for (NSInteger i = 0; i < ownedLabels.count; i++) {
            // An alert button has one line; the rest of the label would be cut without a sign.
            NSString* label = [ownedLabels[i] stringByReplacingOccurrencesOfString:@"\n" withString:@" · "];
            UIAlertActionStyle style = UIAlertActionStyleDefault;
            if (ownedStyles[i].integerValue == 1) style = UIAlertActionStyleCancel;
            else if (ownedStyles[i].integerValue == 2) style = UIAlertActionStyleDestructive;
            int selectedIndex = (int)i;
            UIAlertAction* item = [UIAlertAction actionWithTitle:label style:style handler:^(UIAlertAction* action) { [RiseOnPlatformKitAlerts() removeObjectForKey:@(requestId)]; NSString* value = [NSString stringWithFormat:@"%d:%d", requestId, selectedIndex]; UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", value.UTF8String); }];
            item.enabled = ownedEnabled[i].boolValue;
            [alert addAction:item];
        }
        RiseOnPlatformKitAlerts()[@(requestId)] = alert;
        RiseOnPlatformKitPresent(alert, requestId);
    });
}

extern "C" void RiseOnPlatformKit_DismissAlert(int requestId) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UIAlertController* alert = RiseOnPlatformKitAlerts()[@(requestId)];
        [RiseOnPlatformKitAlerts() removeObjectForKey:@(requestId)];
        if (alert) RiseOnPlatformKitClose(alert);
    });
}

extern "C" bool RiseOnPlatformKit_IsDarkTheme() {
    return UIScreen.mainScreen.traitCollection.userInterfaceStyle == UIUserInterfaceStyleDark;
}

extern "C" bool RiseOnPlatformKit_IsReducedMotion() {
    return UIAccessibilityIsReduceMotionEnabled();
}

extern "C" void RiseOnPlatformKit_Feedback(int cue) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (cue == 1 || cue == 2) { UINotificationFeedbackGenerator* generator = [[UINotificationFeedbackGenerator alloc] init]; [generator notificationOccurred:(cue == 1) ? UINotificationFeedbackTypeSuccess : UINotificationFeedbackTypeError]; }
        else if (cue == 4) { UISelectionFeedbackGenerator* generator = [[UISelectionFeedbackGenerator alloc] init]; [generator selectionChanged]; }
        else if (cue == 0) { AudioServicesPlaySystemSound(1104); }
        else { UIImpactFeedbackGenerator* generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium]; [generator impactOccurred]; }
    });
}