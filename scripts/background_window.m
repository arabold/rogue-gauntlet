// Preloaded into Godot by godot.sh so that a windowed run renders on the GPU without disturbing the desktop.
// Godot activates itself and raises its window at startup and has no option against it, so this overrides the
// AppKit calls behind that: the app never activates, has no Dock icon, and its window is invisible, ignores the mouse
// and never takes the keyboard. The window always reports itself as visible, because Godot stops drawing a covered one.
#import <AppKit/AppKit.h>
#import <objc/runtime.h>

static void Override(Class type, SEL selector, id block) {
	Method method = class_getInstanceMethod(type, selector);
	if (method) {
		class_replaceMethod(type, selector, imp_implementationWithBlock(block), method_getTypeEncoding(method));
	}
}

static void ShowInvisibly(NSWindow *window) {
	window.alphaValue = 0;
	window.ignoresMouseEvents = YES;
	[window orderBack:nil];
}

__attribute__((constructor)) static void KeepInBackground(void) {
	Class app = NSApplication.class;
	SEL setPolicy = @selector(setActivationPolicy:);
	BOOL (*originalSetPolicy)(id, SEL, NSApplicationActivationPolicy) = (void *)class_getMethodImplementation(app, setPolicy);
	Override(app, setPolicy, ^BOOL(id self, NSApplicationActivationPolicy policy) {
		return originalSetPolicy(self, setPolicy, NSApplicationActivationPolicyAccessory);
	});
	Override(app, @selector(activateIgnoringOtherApps:), ^(id self, BOOL ignoreOthers) {});
	Override(app, @selector(activate), ^(id self) {});
	Override(NSRunningApplication.class, @selector(activateWithOptions:),
			^BOOL(id self, NSApplicationActivationOptions options) { return NO; });

	Class window = NSWindow.class;
	Override(window, @selector(makeKeyAndOrderFront:), ^(NSWindow *self, id sender) { ShowInvisibly(self); });
	Override(window, @selector(orderFront:), ^(NSWindow *self, id sender) { ShowInvisibly(self); });
	Override(window, @selector(orderFrontRegardless), ^(NSWindow *self) { ShowInvisibly(self); });
	Override(window, @selector(makeKeyWindow), ^(NSWindow *self) {});
	Override(window, @selector(occlusionState), ^NSWindowOcclusionState(NSWindow *self) { return NSWindowOcclusionStateVisible; });
}
