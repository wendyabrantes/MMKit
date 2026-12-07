import StoreKit
import UIKit

// Presents StoreKit 2's offer-code redemption sheet on iOS/iPadOS 16.3+, where non-consumable
// In-App Purchase Offer Codes are supported. Returns false on older OS versions so C# can fall back
// to https://apps.apple.com/redeem?ctx=offercodes&id=<AppleAppId>.
@_cdecl("MMKit_PresentOfferCodeRedeemSheet")
public func MMKit_PresentOfferCodeRedeemSheet() -> Bool {
#if !os(macOS) && !os(tvOS)
    if #available(iOS 16.3, *) {
        Task { @MainActor in
            let activeScene = UIApplication.shared.connectedScenes
                .compactMap { $0 as? UIWindowScene }
                .first { $0.activationState == .foregroundActive }
                ?? (UIApplication.shared.connectedScenes.first as? UIWindowScene)
            if let windowScene = activeScene {
                try? await StoreKit.AppStore.presentOfferCodeRedeemSheet(in: windowScene)
            }
        }
        return true
    }
#endif
    return false
}
