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

extern "C" void RiseOnPlatformKit_ShowAlert(const char* title, const char* message, const char** labels, const int* styles, int count, int requestId) {
    NSString* ownedTitle = [NSString stringWithUTF8String:title ?: ""] ?: @"";
    NSString* ownedMessage = [NSString stringWithUTF8String:message ?: ""] ?: @"";
    NSMutableArray<NSString*>* ownedLabels = [NSMutableArray arrayWithCapacity:MAX(0, count)];
    NSMutableArray<NSNumber*>* ownedStyles = [NSMutableArray arrayWithCapacity:MAX(0, count)];
    for (int i = 0; i < count; i++) {
        [ownedLabels addObject:([NSString stringWithUTF8String:(labels && labels[i]) ? labels[i] : ""] ?: @"")];
        [ownedStyles addObject:@(styles ? styles[i] : 0)];
    }
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController* presenter = RiseOnPlatformKitPresenter();
        if (!presenter) { NSString* value = [NSString stringWithFormat:@"%d:-1", requestId]; UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", value.UTF8String); return; }
        UIAlertController* alert = [UIAlertController alertControllerWithTitle:ownedTitle message:ownedMessage preferredStyle:UIAlertControllerStyleAlert];
        for (NSInteger i = 0; i < ownedLabels.count; i++) {
            NSString* label = ownedLabels[i];
            UIAlertActionStyle style = UIAlertActionStyleDefault;
            if (ownedStyles[i].integerValue == 1) style = UIAlertActionStyleCancel;
            else if (ownedStyles[i].integerValue == 2) style = UIAlertActionStyleDestructive;
            int selectedIndex = (int)i;
            [alert addAction:[UIAlertAction actionWithTitle:label style:style handler:^(UIAlertAction* action) { NSString* value = [NSString stringWithFormat:@"%d:%d", requestId, selectedIndex]; UnitySendMessage("RiseOnPlatformKitBridge", "OnResult", value.UTF8String); }]];
        }
        [presenter presentViewController:alert animated:YES completion:nil];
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
