// The system share sheet for the "Tell a friend" row in Settings (UIRoot.Share.cs).
#import <UIKit/UIKit.h>

extern UIViewController *UnityGetGLViewController();

extern "C"
{
    // Offers the message and the game's App Store link to Messages, Mail and the rest.
    void IHShareInvite(const char *message, const char *link)
    {
        NSMutableArray *items = [NSMutableArray array];
        if (message != NULL) [items addObject:[NSString stringWithUTF8String:message]];
        NSURL *page = link != NULL ? [NSURL URLWithString:[NSString stringWithUTF8String:link]] : nil;
        if (page != nil) [items addObject:page];
        if (items.count == 0) return;

        UIViewController *host = UnityGetGLViewController();
        if (host == nil) return;
        UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
        // An iPad shows the sheet as a popover and needs somewhere to point: the middle of the screen, no arrow.
        UIPopoverPresentationController *pop = sheet.popoverPresentationController;
        if (pop != nil)
        {
            pop.sourceView = host.view;
            pop.sourceRect = CGRectMake(CGRectGetMidX(host.view.bounds), CGRectGetMidY(host.view.bounds), 1, 1);
            pop.permittedArrowDirections = 0;
        }
        [host presentViewController:sheet animated:YES completion:nil];
    }
}
