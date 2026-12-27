# Phone test checklist

For TEST-002. Run it on one iPhone, one Android phone and one iPad with a real build against the live API. Write down the build number, phone, OS version and date. Add every problem to the [backlog](backlog.md). Delete the test reports afterwards.

| Build | Phone and OS | Date | Result |
| --- | --- | --- | --- |
| | | | |

## Reporting

- [ ] Found pet outdoors: the form says "Using your current location", and the pin on the map is in the right place.
- [ ] Found pet indoors, and with **Precise Location** off: the form shows the uncertainty and a map, and the corrected pin is used.
- [ ] Location refused: the pin can be placed by hand, and **Open Settings** works.
- [ ] Lost pet: no pin until you tap or choose **Use my current location**. Dragging the pin works.
- [ ] Take a photo, then choose one from the library, including an iPhone HEIC photo. The app never asks for the microphone.
- [ ] A wrong phone number or email shows an error before sending.
- [ ] Two quick taps on Submit create one report. Airplane mode during sending, then **Try again**, also creates one.
- [ ] **My reports** opens from the confirmation.

## Map and list

- [ ] Lost and found pins differ in shape, also with a greyscale filter. The tip of the pin marks the spot.
- [ ] Moving the map loads new reports. Filters work. No old pins stay behind.
- [ ] **List** shows the same reports, also two at the same place. **Search a wider area** finds more.
- [ ] A report opened from a pin and from the list shows its contact buttons. Call, Text and Email open the right app.
- [ ] **My location** with permission refused offers Settings.
- [ ] Airplane mode at start: the error is about the connection, and **Retry** works.
- [ ] The HEIC photo from the iPhone shows on the Android phone.

## Moderation (two phones)

- [ ] **Report a problem** thanks you.
- [ ] **Hide this poster's reports** hides all of them on this phone only. **Show hidden posters again** brings them back.
- [ ] After `block-poster`, that phone is told that it can't post.
- [ ] Mark reunited and Delete remove the pin on the other phone after a reload.

## Accessibility

- [ ] Largest text size: the form, filters, list, details, confirmation and My reports can all be read and used.
- [ ] VoiceOver and TalkBack: post a report, and open one from the list, without looking. Labels, errors and status messages are read out. The map behind the list is skipped.
- [ ] Reduced motion: the map jumps instead of flying.
- [ ] iPad: nothing is cut off, in all orientations it offers.

## Links and data

- [ ] Help, Privacy and Terms open.
- [ ] Delete the app, reinstall it and open My reports. Write down whether the old reports are still there (DOC-002), on both platforms.
