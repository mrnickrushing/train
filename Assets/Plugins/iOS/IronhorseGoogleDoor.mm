// Ironhorse Frontier: Sign in with Google on iPhone and iPad (GoogleLink.cs). Opens Google's page in
// ASWebAuthenticationSession, the system's secure sign-in window, and reports the redirect it ends on through the
// callback GoogleLink passes in: status 0 came back (with the address), 1 cancelled, 2 failed. The code in the address
// is traded by GoogleLink itself.
#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>

typedef void (*IHDoorAnswer)(const char* url, int status);
extern "C" UIViewController* UnityGetGLViewController();

@interface IHGoogleDoorAnchor : NSObject <ASWebAuthenticationPresentationContextProviding>
@end

@implementation IHGoogleDoorAnchor
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession*)session
{
    UIWindow* window = UnityGetGLViewController().view.window;
    if (window) return window;
    for (UIScene* scene in UIApplication.sharedApplication.connectedScenes)
        if ([scene isKindOfClass:UIWindowScene.class])
            for (UIWindow* w in ((UIWindowScene*)scene).windows) if (w.isKeyWindow) return w;
    return [[UIWindow alloc] init];
}
@end

static ASWebAuthenticationSession* ihDoor;
static IHGoogleDoorAnchor* ihDoorAnchor;

extern "C" void IHGoogleDoorOpen(const char* url, const char* scheme, IHDoorAnswer answer)
{
    NSURL* page = [NSURL URLWithString:[NSString stringWithUTF8String:url]];
    if (page == nil || answer == NULL) { if (answer) answer(NULL, 2); return; }
    ihDoor = [[ASWebAuthenticationSession alloc] initWithURL:page
                                           callbackURLScheme:[NSString stringWithUTF8String:scheme]
                                           completionHandler:^(NSURL* back, NSError* error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (back) answer(back.absoluteString.UTF8String, 0);
            else answer(NULL, error.code == ASWebAuthenticationSessionErrorCodeCanceledLogin ? 1 : 2);
            ihDoor = nil;
        });
    }];
    if (ihDoorAnchor == nil) ihDoorAnchor = [IHGoogleDoorAnchor new];
    ihDoor.presentationContextProvider = ihDoorAnchor;
    if (![ihDoor start]) { ihDoor = nil; answer(NULL, 2); }
}
