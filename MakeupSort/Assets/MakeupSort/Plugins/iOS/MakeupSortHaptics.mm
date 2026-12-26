#import <UIKit/UIKit.h>

// style 0 为 Light Impact，1 为 Medium Impact。只在主线程调用。
extern "C" void MakeupSortHapticImpact(int style)
{
    static UIImpactFeedbackGenerator *light;
    static UIImpactFeedbackGenerator *medium;
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        light = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        medium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    });

    UIImpactFeedbackGenerator *generator = style == 0 ? light : medium;
    [generator impactOccurred];
    // 让下一次落入时马达已经就绪，减少和声音之间的延迟。
    [generator prepare];
}
