# Meta Quest Candidate-Build Checklist

## Build record

- Date:
- Tester:
- Git branch and commit:
- APK filename or SHA-256:
- Headset model and OS version:
- Unity version:
- Input methods in this build: controllers only / controllers and hands

## Install and startup

- [ ] APK installs without an ADB error.
- [ ] App launches without returning to the Quest home screen.
- [ ] Passthrough appears.
- [ ] Head movement updates the view correctly.
- [ ] Controllers or tracked hands appear and remain responsive.
- [ ] No repeating error is visible in the device log.

## Formula workflow

- [ ] The formula field accepts keyboard input.
- [ ] `x^2+y^2` generates a bowl-shaped surface.
- [ ] `x^2-y^2` generates a saddle-shaped surface.
- [ ] `sin(x)cos(y)` generates an oscillating surface.
- [ ] Invalid input displays a useful error and does not crash.
- [ ] Division by zero or an invalid domain leaves gaps instead of producing extreme geometry.

## Cross-section

- [ ] The cut row appears between the range controls and the keyboard.
- [ ] Turning the cut on draws a curve along the surface and a translucent cutting plane.
- [ ] The arrow buttons move the plane one gridline per press.
- [ ] Tapping the cut value accepts a typed position from the number keys, applied with the enter key.
- [ ] A typed position outside the domain clamps to the edge and says so.
- [ ] Switching the cut axis turns the plane and the curve follows the other coordinate.
- [ ] Changing the domain with the range controls leaves the plane inside the plotted area.
- [ ] The equation shown beside the graph matches the surface and the current cut.
- [ ] `1/x` marks its discontinuity in red rather than letting the curve stop without explanation.
- [ ] `1/x` does not join its two sheets with a vertical wall.
- [ ] `tan(x)` behaves the same way at its asymptotes.
- [ ] A cut position where the surface is undefined explains itself instead of going blank.

## Direct manipulation

- [ ] The handle on the plane's top edge can be hit with a ray at normal viewing distance.
- [ ] Selecting the handle and moving the pointer drags the plane; releasing leaves it in place.
- [ ] The plane itself can be grabbed as well as the handle.
- [ ] The plane does not jump at the moment the drag starts.
- [ ] Dragging still moves the plane the expected way after the graph has been rotated.
- [ ] The cut value on the panel keeps up with the drag.
- [ ] The plane settles onto a gridline when released close to one.
- [ ] A drag that reaches the end of the domain stops there rather than escaping.

## Quest shortcuts

- [ ] The right thumbstick rotates the graph, with no drift while it is centred.
- [ ] Clicking the right thumbstick resets the view.
- [ ] The A and B buttons enlarge and reduce the graph.
- [ ] Shortcuts do not fire accidentally while the panel is being used.

## Hand tracking

Skip this section for a controller-only build, and record it as **Not
implemented** rather than as a failure.

- [ ] Hand tracking is switched on in the headset's own settings before testing starts.
- [ ] Hands are tracked and show a ray.
- [ ] No stray ray is left behind at floor level by an input method that is not in use.
- [ ] Pinching selects buttons on the panel.
- [ ] Pinching the plane handle starts a drag, and releasing the pinch ends it.
- [ ] The handle can be hit by pinch without several attempts.
- [ ] Putting the controllers down and picking them up again switches cleanly in both directions.
- [ ] A hand and a controller visible at the same time do not fight over the same target.
- [ ] Record which input method is recommended for the demonstration.

## Stability and performance

- [ ] Interaction remains responsive at the default resolution.
- [ ] Maximum supported resolution does not crash or freeze the app.
- [ ] Dragging the cutting plane stays smooth at the maximum resolution.
- [ ] Ten formula changes in succession complete without a crash.
- [ ] The app remains stable for at least 10 minutes.
- [ ] Any visible frame-rate drop is recorded with the formula and resolution that caused it.

## Result

- Overall: Pass / Fail / Blocked
- Failed step(s):
- Input method recommended for the demonstration:
- Notes:
- Screenshot or video location:
- Device log location:
