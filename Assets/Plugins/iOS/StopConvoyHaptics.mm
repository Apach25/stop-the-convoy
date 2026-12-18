// Taptic Engine impacts for Haptics.cs (DllImport "__Internal"). style: 0 light, 1 medium, 2 heavy.
#import <UIKit/UIKit.h>

static UIImpactFeedbackGenerator* s_generators[3];

extern "C" void CG_Haptic(int style)
{
    if (style < 0 || style > 2) return;
    if (s_generators[style] == nil)
    {
        UIImpactFeedbackStyle s = style == 0 ? UIImpactFeedbackStyleLight
                                : style == 1 ? UIImpactFeedbackStyleMedium
                                             : UIImpactFeedbackStyleHeavy;
        s_generators[style] = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
    }
    [s_generators[style] impactOccurred];
    [s_generators[style] prepare];   // keep the engine warm for the next shot
}
