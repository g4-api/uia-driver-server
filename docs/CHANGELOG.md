# Changelog

All notable changes to the UI Automation (UIA) Driver Server are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Each version heading matches a GitHub release tag
without its `v` prefix.

## 2026.12.31.53

### Added

- W3C actions accept the key tokens from `\uE054` to `\uE05D`, the navigation keys of the keypad.

### Changed

- `POST session/{session}/user32/layouts` and `POST session/{session}/actions` answer 404 for an unknown session before
  they change the keyboard layout or move the mouse.

### Fixed

- An empty entry in an actions request is answered with 400 instead of 500.
- A `pointerMove` with a wrong coordinate, origin or element is rejected with 400 before any action runs. It used to
  fail with 500 in the middle of the request and could leave keys pressed.

## 2026.12.30.52

### Added

- `DELETE session/{session}/actions` releases the keys and mouse buttons a session still holds.
- Key names for the left and right modifiers (`LCtrl`, `RCtrl`, `LAlt`, `RAlt`), `Shift`, `Pause` and the numeric keypad,
  such as `Num 5` and `Num Enter`.

### Changed

- A keyboard `delay` of `0` means no pause. A request without a `delay` still pauses 100 milliseconds. See
  [Keyboard input](endpoints.md#keyboard-input).
- An unknown key, a character the layout cannot type, an unsupported layout and a delay outside 0 to 60000 are rejected
  with 400 before a key is pressed. The driver used to skip them, press a wrong key or wait forever.
- Text with a line break is rejected, because the driver cannot type it. The line break used to be dropped.
- Keyboard and actions requests of all sessions run one at a time, so their keys never mix.
- W3C actions run all input sources together, tick by tick.
- A layout change waits until Windows confirms it.

### Fixed

- A shortcut that fails halfway releases the keys it pressed.
- Input that Windows refuses is reported with 500 instead of success.
- Error responses carry their message. They were empty.
- A request without a required field is answered with 400, and a request on an unknown session with 404. Both could be
  answered with 200.
- Keyboard requests without `options` work and use the defaults.
- Special keys in W3C actions, such as Shift, Enter and the arrows, reach the application.
- Pause no longer types a space.
- Typing `€` enters the euro sign. It used to press F6 and 4.

## 2026.12.29.50

### Changed

- The `Xpath3` engine uses the `G4.Xpath.Uia` package, the new name of `Uia.Xpath`. Locators return the same results.

## 2026.12.24.49

### Added

- A second XPath engine, `Xpath3`, built on the [Uia.Xpath](https://github.com/g4-api/uia-xpath) library. It evaluates
  the complete locator as XPath 3.1, so a locator can use functions such as `contains` and `starts-with`, every axis,
  unions and grouped positions such as `(//Button)[2]`. See [XPath engines](locators.md#xpath-engines).
- The `xpathEngine` option of `uia:options` selects the engine of one session. The `--xpath-engine` argument and the
  `XpathEngine` setting in `appsettings.json` select the default of the server. An unknown name is rejected.
- On `Xpath3`, a lookup the engine rejects still answers 404 `no such element`, and its message names the cause after
  `Reason:`, for example an XPath syntax error.
- The release includes the SaxonCS-HE license and a third-party notice in the `licenses` folder.

### Deprecated

- The original XPath engine, now named `Legacy`. It stays the default in this release, so existing flows run
  unchanged. `Xpath3` becomes the default in the next release, and `Legacy` is removed after that. Test your flows on
  `Xpath3` now. [What changes for existing locators](locators.md#what-changes-for-existing-locators) lists the
  differences.

## 2026.12.14.48

### Added

- A locator can use the relative steps `.` and `..` when it is sent to an element (`/element/{id}/element` and
  `/element/{id}/elements`). `.` keeps the element, so `./Text` is the same search as `Text`, and `..` moves to the
  parent element. Both steps work anywhere in a locator, for example `./../Text` or `Text/..`.

### Fixed

- A locator that started with `.` or `./`, such as `./Text[@Name='Total']`, always answered 404 because the step had no
  condition to search with. Plugins that read a value from the current element of a loop therefore never found the
  element.

## 2026.11.27.47

### Changed

- The release pipeline runs the unit tests (`TestCategory!=LocalOnly`) before it builds the driver, and publishes a
  release only when every test passes. It can also be started by hand (`workflow_dispatch`), because pushes that change
  only workflow files do not start it.

## 2026.11.26.46

### Fixed

- A new application session brings the application window to the front, whether the driver started it or mounted
  it. An application launched from a background process could open behind the active window, and User32 clicks at
  its screen points then landed on the window in front without an error.
- Deleting a mounted session succeeds and removes the session. Reading the name of a process the driver did not start
  threw, so the request failed with 500 and the session stayed. The mounted application keeps running, as before.

### Changed

- A push that changes only changelogs or workflow files no longer starts a release.

## 2026.11.25.45

### Fixed

- A mouse input built for an element id now targets that element's top-left clickable point. The check was
  inverted: a known element got the cursor position, and an unknown one threw `KeyNotFoundException`. An unknown
  element now falls back to the cursor position.

## 2026.11.25.44

### Fixed

- A W3C `pointerDown` or `pointerUp` action with button 1 presses and releases the middle button. It pressed the
  left button before. Button 2 is still right, and every other button is still left.

### Changed

- The element mouse-move route documents that it uses the request's offsets as they are sent.
- The endpoint reference describes the pointer button mapping, and the README describes the build instead of
  linking to a guide outside the repository.

## 2026.11.25.43

### Fixed

- `MiddleCenter`, and any alignment the driver does not recognize, applies `OffsetX` and `OffsetY` like every other
  alignment. Clicks that name only an alignment still land exactly on the center.

## 2026.11.17.42

### Added

- OCR support in the Emgu builds.

## 2026.11.08.41

### Changed

- Restructured the README and expanded the documentation.

## 2026.10.23.40

### Changed

- Refined element text resolution and its documentation.

## 2026.10.23.39

### Added

- Scan-code mapping for the Windows keys, F11 and F12, with tests.
