# Change log

## [9.4.1] - 2026-12-31

- Installing a package that needs the Adjust SDK adds its registry scope on OpenUPM.

## [9.4.0] - 2026-12-28

- Add `EditorDevice`, for the Editor only: what the phone and the store that the Editor stands in for remember about the game, such as a permission or a purchase. Each developer has their own for each project, in `UserSettings/RiseOn/Device.json`, outside the game's data and Git.

## [9.3.0] - 2026-12-25

- The Editor tells you when RiseOn packages in the project have newer versions: a window once each time it opens, and a log warning in every build. Skip a version, or turn the warning off, in Project Settings > RiseOn or with the action `core.updates.set`.
- Project Settings > RiseOn lists the packages to update first, with **Update All**.
- Fix a change of several packages, or of one whose dependencies ask for different versions of the same RiseOn package, that stopped with "Conflicting package graph identities". The Package Manager takes the highest version.
- The button of a package change is busy from the click, not only once the versions are read.

## [9.2.0] - 2026-12-25

- `GeneratedText` compares a generated file with what a pack would write now, and counts CRLF and LF as the same.

## [9.1.0] - 2026-12-25

- An iOS build raises every pod to the game's minimum iOS version, as Xcode 27 refuses pods that name one below iOS 15.

## [9.0.0] - 2026-12-24

- **Breaking:** `com.riseon.core.platformkit` is gone. Its dialogs are `PlatformSdk.ShowAlertAsync` in the new package `com.riseon.platform`.
- **Breaking:** `PlannedLeave` only holds the mark: `Begin` and `IsActive`. `During` and `Next` are gone, as they guessed when the player came back. Open a web page, the store page or any other outside screen with `PlatformSdk`, which marks it and knows when the player is back.

## [8.1.0] - 2026-12-23

- Add `Result<TCode>`, `Result<T, TCode>` and `ResultError`, which the async calls of every RiseOn pack return.
- Add `PlayCheck`: on entering Play Mode, a pack that is not set up yet logs one warning that names its settings page. Play goes on.
- `unity command riseon settings` lists the settings assets of every installed pack and their values, and the action `core.settings.set` changes them with a preview.
- The **RiseOn** overview lists the settings page and the issues of every installed pack, not only of the few that registered themselves.
- Add `SettingsAssetUtility.PlannedChange<T>`: the file an action's preview lists when it writes a settings asset.
- Add `PlannedLeave`: marks a payment sheet, sign-in, permission prompt or store page, so that coming back from it does not count as a new visit.
- Stop removing `Unity.Pipeline.Attributes` from Players. The filter broke every Player build that also contains Unity Services Core, for example through In-App Purchasing.

## [8.0.21] - 2026-12-20

- Preserve file change plans across CLI JSON serialization when Unity must compute the final asset or metadata hash during Apply.

## [8.0.20] - 2026-12-20

- Install the current AI guide and skills once. Leave edited files and unrecognized instruction blocks untouched.

## [8.0.19] - 2026-12-19

## [8.0.12] - 2026-12-18

- Publish Core 8.0.11 with corrected Odin 4.1 metadata.

- Publish this patch with the full UPM tooling commit 1640fe3.

- Publish Core with the Odin Inspector 4.1 tooling pin.

- Publish the Odin Inspector 4.1 tooling migration with the corrected registry gate.

## [8.0.7] - 2026-12-18

- Update every Core Odin gate and generated test contract to `ODIN_INSPECTOR_4_1` for Odin Inspector 4.1.

## [8.0.6] - 2026-12-18

- Remove retired Utils paths and publish the Odin Inspector 4 tooling release.

- Publish the corrected package version for the immutable release tag.

- Publish this patch with the corrected UPM release workflow pin.

- Publish the Odin Inspector 4 gate migration with the refreshed release tooling pin.

- Publish the Odin Inspector 4 gate migration for Unity 6000.7.

## [8.0.0] - 2026-12-17

- Add the RiseOn settings overview and bounded package catalog with dependency-aware changes, scoped-registry preparation, and deferred Package Manager operations.

- **Breaking:** Unity 6000.7.0f1 is now the minimum supported Editor version.

- Prepare exact package dependency closures against Unity 6000.7 metadata, with stale-plan validation before the atomic Package Manager request.
- Preserve caller indentation and icon size in section-list inspectors; retain both original layout tests and the additional indent coverage.
- Use the Unity 6000.7 EntityId and SceneHandle APIs throughout this major-only package; earlier Editor compatibility branches are removed.

## [7.0.0] - 2026-12-16

- Distinguish missing issue providers from successful empty results. Discard partial diagnostics on provider failure and keep exception details local.

- Project explicitly tagged settings diagnostics into AI results without exposing private UI text, object references or fix callbacks. Preserve existing settings UI and build validation behavior.

- Collect imported dependency revisions within a stable dependency generation. Tolerate unrelated artifact processing only after two matching complete snapshots; invalidate stale caches and bound failed collection attempts.

- Break AI command identities over to the Core prefix; migrate Core, Data and Data.Cloud consumers together.

- Classify untargeted setup diagnostics consistently in settings and build filters. Match the all-platform target regardless of case.

- Edit names directly in section headers. Preserve the drag and remove hit areas and release search focus before replacing a picker. Provide space for choices opened from icon buttons.

- Rename the package family and repository from Utility to Core: use `com.riseon.core` package IDs and `RiseOn.Core` namespaces/assemblies, including subpackages. Update manifests, Git URLs and assembly references. No old-identity compatibility aliases are provided.

### Changed

- Preserve ordinary AI action plans across Unity JSON roundtrips while requiring a live, single-use token for secret inputs.

- Preserve the caller icon size after script field rendering, including failed draws.

- Breaking migration: replace manifest dependency `com.riseon.core` with `com.riseon.core@7.0.0`, and change `RiseOn.Core` namespace and assembly references to `RiseOn.Core` (including Editor, Generator, Tests and TestSupport references). Rename utility types such as `LogUtils`, `TransformUtils` and `HelpBoxUtils` to `LogUtility`, `TransformUtility` and `HelpBoxUtility`. No compatibility aliases are provided.

### AI CLI P1 root rewrite

- Use Json.NET resolved contracts for both action schemas and strict parsing; execute package selections as one asynchronous typed request with pack-owned identity policies. Editor issue fixes share the async entry point.

- Generate schemas and enforce strict typed registration, mask secret plans/results, persist terminal package outcomes and rollback, filter issue scopes, and exclude unrequested Pipeline attributes from Players.

- Centralize typed action validation, plan dependencies, atomic registration and durable package ownership; add regression tests.


Any significant changes to `com.riseon.core` are noted here. Format according [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), numbered according to [Semantic Versioning](https://semver.org/).

## [6.1.3] - 2026-12-11

### Changes

- Singleton consumers no longer receive a linker assembly attribute from the source generator; Unity retains the registration at Minimal and Low stripping, so multiple generators can coexist in one assembly.
- Consumers do not need to declare `AlwaysLinkAssembly`; remove any temporary consumer declaration after upgrading to this version.
- The shared generator regression now exercises all RiseOn generators in one aliased consumer assembly and checks the package metadata and C# byte contracts together.


## [6.1.2] - 2026-12-11

### Fix

- Dev selects in popup as soon as the opening animation finishes receiving exactly one selection and the popup closes. The replaced callback does not stop or complete the new effect. The cancellation queue holds new requests arising from the previous cancellation callback.
- Dev refreshes the list while completing the layout and still receives the next update.
- Dev browses folder, changes tabs or calls `Present` multiple times in the same picker reclaimed callback and abandoned page content, even if fade was changed midway.
- Dev closes popup while waiting for layout, opening list or loading section without error delay job reopening popup, resizing or gaining focus.
- Dev changes focus request or Package Manager job does not get old callback complete new request; Deferred asset saving holds requests that arise while saving.

## [6.1.1] - 2026-12-10

### Fix

- Dev uses `Section` in Inspector and Project Settings to keep correct value column between rows. `Section` and `SettingsPage` restore the label width mode of caller, even if the context changes width within the same draw.
- Dev uses section list, nested inspector and `DirectionExt` gets back layout of the drawing area when the child drawer exits the GUI prematurely. enum select fields, dropdown and drawing field via `RectFieldUtility` keep value display state mixture of the outer drawing area.

- Dev uses the inspector to hide the title and keep its original folded state object when the object picker ends its draw early.

## [6.1.0] - 2026-12-09

- Dev opens DropdownField and receives the correct light/dark palette on Unity's overlay, including the shared panel; Changing the theme when the menu opens also updates the menu and removes the scope when closed.
- Dev uses UIToolkitTheme for all child controls of the runtime view, including scroll bars and checkboxes when changing light/dark. The emulated view no longer depends on the default light color of the Unity theme.

## [6.0.0] - 2026-12-08

### Fix

- Dev Preview/Refactor receives compiler and scanner progress tracked by CPU time and progress output; A job in progress may run for more than 60 seconds. Editor has a progress bar with a Cancel button; cancel and stop the process, wait for the recall, then report `OperationCanceledException`, do not write the project script.
- Dev running batchmode gets a clear crash error when there is no CPU or stdout/stderr progresses for 300 seconds, with PID, time and final output. This is a silence that is refreshed by activity, not a total time limit. Scanner detects assembly, context and script milestones according to actual work.
- Maintainers share supervisor with Python compiler/scanner/generator; supervisor monitors both the CPU process tree and the declared log file, supports Ctrl+C and revokes child processes. Test scripts no longer have a fixed deadline of 60/90 seconds.

- Dev refactor uses file-based reference metadata; scanner does not copy the entire PE of every DLL to the heap, reducing I/O and unnecessary memory needed for semantic binding.

- Dev uses Preview/Refactor with a key with the same valid overload group name in 
ameof` to get the correct references of the target type; Unrelated groups remain the same. Preview still rejects binding that is ambiguous, unresolved, or different between conditional branches.

### Change

- Tool writer switched to Utility 6: `CodeRename.Plan` check all scripts before Apply; Preview merges Editor, Player, rejected scripts and all conditional branches (maximum 10 symbols per file). Dev gets new preview when any script changes. Packs share process supervision, workstation GC and rollback.
- Test writer references `RiseOn.Core.TestSupport` to use `FileGuard`; No need to enable Utility testables. Helper restores bytes/meta and only deletes folders created by scope.


## [5.1.3] - 2026-12-07

### Fix

- Dev uses `CodeRename` (change key name, ID in settings) to receive analysis progress running GC workstation: peak memory on 32-core machine reduced from about 4.5 GiB to 0.65 GiB, initial run when the disk cache is cold no longer exceeds the 60 second limit.

## [5.1.2] - 2026-12-07

Dev updates patch 5.1.2 keeping the public API intact.

### Fix

- Dev chooses package version to receive caret SDF balanced between click area and tooltip; dev open submenu of `SearchWindow` get anti-aliased vector triangle, change color according to theme Editor. Dev reads the path in the search results with the mark `/`.
- Dev uses `SettingsTree.Draw`, `SettingsTree.Begin`/`End` or Odin wrap in `SettingsPage.Begin` get shortened long label with ellipsis and tooltip contains the full name and original description. Dev uses `Section` to receive and process the bar regular, foldout and bar with checkbox; The value range and operations remain the same.
- Dev uses `[ValueDropdown]` and `[LabelText]`/`[Tooltip]` in receive settings shortened label and full tooltip; Inspector normally keeps the label intact.
- Maintainer running singleton test over two Play sessions does not reload the receiving domain checks and waits to destroy duplicates with deadlines according to frame, keeps checking the first instance, interface keys, number of Awake and reset/registration times in the second session.
- Core metadata import maintainer receives files with last newline, preserving GUID.
- Maintainer runs EditMode test to check real Odin drawer string and run test PlayMode has graphics to check vector triangles in two themes with anti-aliased pixels.

## [5.1.1] - 2026-12-05

### Fix

- Dropdown `SearchWindow` only expands to a maximum of twice the width of the open button, limited to the work area of the screen contains the host. The name is too long and shows three dots when approved and search; The style column and label chip are still visible, and the short name page remains the same width.

## [5.1.0] - 2026-12-05

### Added

- `SearchNode` and `SearchChoice<T>` have optional property `SecondaryLabel` and `BadgeLabel`. `SearchWindow` aligns plain text sub-columns and label chips to each page, keep metadata next to shortened name, search for metadata after name and add content Add this to the line's tooltip.
- The preview of `CodeRename` provides file-specific `ReferenceCounts` and immutable `TotalReferences` . The count is taken from the log locations bound to the symbol in the out-of-process tool, including XML cref, to check and confirm the correct range before writing the script.

### Fix

- `SearchWindow` shorten long names with ellipsis when window reaches screen limit figure; standard hover color and different colors selected by keyboard. The metadata text is clear is better in both themes, even when hovering or selecting, but still subpar compared to the name.
- Changing metadata after the first search will update the key and re-filter the results while keeping it the same query. Enables or disables the last draggable item in `OpenOrder` to be visible or hidden tie the handle immediately.
- Non-finite column measurement uses spare width and only retests up to three times; waits when the font is not ready, change the list size or the font allows re-measurement.

## [5.0.0] - 2026-12-05

### Change

- Dev uses Singleton to receive registration `ISingleton<T>` with type from source generator, including many keys and inherited keys. The runtime does not detect interfaces using reflection.
- Upgraded dev sets singleton key and key containing class at `internal` or `public`, uses closed key; The abstract generic base can still be used through closed child components. Generator reports `RISEONUTILS004` if the component cannot be assigned to a key and `RISEONUTILS005` if the key cannot be accessed by the generated registration class.
- The publisher selected **major 5.0.0** for the singleton key compile constraint; calls `Ins`, `HasIns`, `ExistIns` and lifecycle remain the same.

### Fix

- Dev using `CodeRename.Preview` gets real results when child process exits itself just in time to wait. The suspended process is terminated and revoked before reporting `TimeoutException`; process end error is held in `InnerException`.
- The issuer specifically classified the process management fix as **patch**; `CodeRename` public API remains the same.

## [4.2.0] - 2026-12-05

### Added

- Dev writes UI runtime, simulation or Settings with UI Toolkit using `IconElement` with `IconShape`, `style.color` and `DiskColor` to draw icons with round, scaled strokes follows the content area and optional circular disk, regardless of the font glyph.
- Maintainers use common internal path definitions for UI Toolkit and uGUI via friend assembly Utility.UI; test EditMode checks center, bounds and stroke width.
- Publisher selected minor **4.2.0** for additional icon API; The old call site remains the same.

### Fix

- Dev sets a semi-transparent tint for `IconElement` to receive even alpha at the intersection of the strokes; The tip of the line and the connecting corner are still rounded.

## [4.1.0] - 2026-12-04

### Added

- Picker writer transmits `tooltip` individually to each `SearchChoice<T>`; tree line and search results using the same plain text tooltip. Omitting this parameter then tooltip uses labels with format tags removed. The existing calling API remains the same.
- The publisher uses minor **4.1.0** for the new optional parameter.

## [4.0.2] - 2026-12-04

### Fix

- Dev reads XML summary of ObjectSearchWindow using American English spelling `labeled`.

## [4.0.1] - 2026-12-03

### Fix

- Dev pulls objects onto the SectionList header when multi-edit will add the end of each list, preserving object order and an Undo/Redo operation for every target; drop between rows using valid positions of each list.
- Maintainer uses local const PascalCase in Section; Values, API and serialize data remain the same.

## [4.0.0] - 2026-12-03

### Added

- Dev creates Custom direction using 
ew DirectionExt(customAngle)` with angle in degrees, counterclockwise from the right side; This public constructor is included with the next Core major release.

### Fix

- Dev adds enum using SectionList when multi-edit will add each missing target, keeping enum order and not creating duplicate values; menu selects missing values ​​in at least one target, including aliases with the same value.
- Dev uses SectionList.New to receive factories for each owner when clicking + or selecting None; Each target receives its own instance and the same Undo/Redo operation.
- Utility installer uses current registry, Git or local instructions; README removes outdated pending 2.2.0 release status.

### API changes and upgrades

- The next Core major upgrade dev does not reference the Editor implementations that have been converted to internal: AllowGenericsAttributeDrawer/Processor, ChoiceEnumDrawer/PropertyDrawer, ValueDropdownChoiceDrawer, DirectionExtDrawer, EnumLabelAttributeDrawer, RecursiveFoldoutDrawer, ScriptFieldAttributeDrawer, ReplaceTypeMenuDrawer, SectionGroupAttributeDrawer, SectionListAttributeDrawer and SectionReferenceAttributeDrawer.
- Dev continues to use attribute on data to let Odin/Unity choose drawer; Use the Find References In Scene BETTER menu and Replace Component instead of calling FindReferencesTool/ReplaceComponentTool directly. Other public bases, hooks, and utilities keep the current contract.

## [3.0.0] - 2026-12-02

### General synchronization

- Maintainers use the launcher, checklist and lint/release workflow along with UPM revisions with SHA/digest checks. Dev runs `python tools/riseon.py check` according to CONTRIBUTING; The source repo holds tooling outside the archive package.

- The user looks up the source repository from the metadata package and installs the correct version of the manifest in the README example. Maintainers check C# bytes in worktree, Git blob and archive before release; version remains the same until release.

### Maintenance

- Maintainers exporting tarballs from subfolders retain source format thanks to each package's attributes; Document links between packages use independent URLs.

- Maintainer receives metadata repository in correct directory and C# source has BOM, CRLF, no last newline; The installation documentation uses the version in the manifest.

### Added

- `[SectionGroup(ToggleShuts = true)]` (and parameter `toggleShuts` of `Section.Foldout`): cell `Toggle` does not tick, the item is completely closed, folded and cannot be opened; tick, the item opens and folds and opens as usual. For features whose settings are meaningless when turned off.

### Fix

- Dev uses CodeRename to receive reference by identity of Roslyn symbol, including `using static`, alias, generic/nested, 
ameof`, argument of attribute and XML `cref`; Selecting an enum in a closed generic type will change the member on all constructions of the same definition.
- The maintainer looks for a helper that only serves a function right at the end of that function as a static local that receives explicit context/data, including Editor, runtime and source generator helpers; callback holds the correct delegate when registering and removing the event.

- Dev names pause handler or namespace with C# keyword but still receives valid registration code; generator uses persistently encoded metadata names for hints and registration classes.
- Dev uses CodeRename with an enum or enum/namespace type named keyword to receive full preview and only change members of the correct type in the correct assembly.
- Dev reads IntelliSense to receive complete XML comments; The HelpBox describes the auto-wrap button and the width used to calculate the layout, but does not commit to a minimum width.

- Dev locking the list with DisabledScope will block drop and cancel pending enum/object selection; re-enabling does not insert the old selection. Gap/highlight is cleared when disabled mid-drag.
- Dev drags object into list to receive gap and line offset in integer points in each animation frame; The easing state continues.
- Dev reads documentation only receives public API instructions; The child README holds the integration instructions in place of the parameter and default tables.

- Devs using Undo can separate parent to root; Replace Component checks the target field and retrieves the temporary object even if it fails.
- Devs using settings are correctly notified of the nested Resources key/Editor and can move assets when the destination folder does not exist.
- Inspector multi-edit updates all targets; The picker holds both main/subasset and closing the ordered popup will remove the Undo event.
- Drawer flags handle ulong bit 63 and signed type; DirectionExt takes the preset angle when switching to Custom and does not fix it when disabled.
- Narrow settings line up HelpBox buttons; tabs/labels use ellipsis, layout animation receives integer points.
- Generator rejected protected/private protected constructor; Registering a duplicate pause handler reports an error instead of overwriting it.
- Capture Game View uses the RiseOn/Utility menu and is compiled for all Editors.

### API changes and upgrades

- Dev replaces `CodeRename.Find/Members(string, renames)` with `Preview(typeof(T), renames)` before regenerating T, displays `plan.Paths`, then calls `Apply(plan)` from the separate Refactor node. Import/Apply data does not automatically correct the script.
- Dev uses `AdditionalAttributes` on wrapper instead of fixing `ForwardAttributeProcessor.ValueAttributes/CollectionAttributes`. Processor, HoverUtility and CaptureGameViewTool are internal Editor details.
- Dev uses callback `onFold(open, alt)` of SessionState foldout to propagate Alt+click to all children. The consumer must recompile because the SessionState overload takes an eighth callback parameter. Delegate holding a seven-parameter signature must wrap the call with a lambda or change to an eight-parameter signature with callback.
- Dev inherits SearchWindow and overrides OnDestroy and must call base; No need to change serialize data.

## [2.1.0] - 2026-11-27

### Added

- `PlatformMarks`: Unity Android and Apple icons (like Build Profiles), instead of text Android and iOS have the value of two platforms standing side by side; `Width` is the width of the image The icon's real .
- `ChoiceSearchWindow.OpenOrder`: drop-down multiple selection in order, drag lines to change order.
- `SearchWindow.AllowReorder`, `SearchWindow.MoveRows`: for separate windows, drag and change line order, the lines slide to the new place.
-  `RepaintUtility.Request()` : redraw the GUI drawing window at the next tick, including Project Settings.

### Fix

- Effects on Project Settings page (fold open, slide tab, Android/iOS tile pair switches between one and two lines, rotation) stands midway until the mouse moves; Now it runs all the way through.

### Change

- `PlatformFieldUtility` puts the platform icon in front of each box instead of the words Android and iOS.
- `DeferredSave` waits even when drop-down of `SearchWindow` is open, so a series of changes in drop-down only writes the file once when it closes.

## [2.0.0] - 2026-11-26

Large version because `PackageJobs` and `PackAdapters` omit parameter `owner` (see Change): pack calls them must be corrected accordingly.

### Added

-  `IEditorPauseHandler` : stop the game in Editor where the real machine stops Unity. Pack calls `IEditorPauseHandler.Pause()` / `Resume()` (nested counts); If the game doesn't have its own class, `Time.timeScale` goes to 0 and the sound stops. The game defines how to stop with a class setting `OnPause` / `OnResume` ; The pack's source generator finds and registers that class, the analyzer reports error `RISEONUTILS001` - `003` . Outside of the Editor, the two functions do nothing, just print a warning each time they run.
- `Section.CutLabel`: single-line label style that truncates with "..." in narrow layouts and lets the row allocate text width automatically. The waiting row shown while `PackageRow` changes versions uses it to avoid overflow.
-  `[NoRowShade]` and `SectionRows.Shaded` : list `[SectionList]` (or `EnumMap` of `com.riseon.serialization` ) without alternating stripes, for lines where each line is a separate item.
- `legacy settings issue API (renamed to IssueDescriptor)(message, fixLabel, fix)`: settings header information box for one thing about how setup is running, not what's missing (like pack is running class defaults to a game class that does not exist), a box with an information icon, possibly a button. `IsInfo` is true to it; It doesn't stop the build, and the build check of the package that created it has to be removed from printing warnings.

### Change

- Items with tick boxes on the bar (`Section.Foldout` with `toggle`, `Toggle` of `[SectionGroup]`): when not ticked, it can still be opened and edited like any other item, to fill in the settings set before turning on. Previously unchecked items could not be opened.
- Bar with name box ( `titleField` of `Section.Foldout` , `TitleField` of `[SectionList]` , like plan collapsible): click on the empty part of the title column after the name box to also fold open, like a regular bar; Previously, it showed an open and folded arrow.
- The button in the message box ( `HelpBoxUtility.Draw` ) is at least `ButtonWidth` wide. Buttons with longer labels are as wide as the label, instead of cutting the label.
- Alarm box with button (`HelpBoxUtility.Draw`): when placing the button below the text, the box is lower, like in a narrow window, the button goes down to the right corner below the text and the text takes up the entire width of the box; change accordingly even while dragging the window.
- `PackageJobs`: button pressed (Install, Update, Uninstall, Update All, select version) rotates waits in place until Package Manager finishes, hovering to show the job is running; line private wait loop in drop section. The start button changes the package drawn with `PackageJobs.Button(rect, label, key)`; Another control calls `Press(key)` and asks for `Spins(key)`. `Change(what, add, remove)`, `Begin(what)` and 
ew PackAdapters(core, all)` are not recognized `owner` too; `DrawRunning(owner)` and `PackAdapters.Owner` dropped. Pack calls them and then leaves them `owner`, uncall `DrawRunning`, and draw the package change button with `PackageJobs.Button`.

### Fix

- Open drop-down select value (`ChoiceSearchWindow`, any enum cell of settings page) from in a list, such as the type box of an IAP product, no longer causes the Console to report `EndLayoutGroup: BeginLayoutGroup must be called first`: measurement drop-down window opens after the page's draw, instead of drawing in between.
- Settings page redraws as soon as Odin drawer asks for another turn (`GUIHelper.RequestRepaint`), like Odin's windows do. Previously, the page waited until the next mouse hover, so an item should be opened has a box on the bar (like Weight of a collapsible plan) but sometimes it appears that the box is in the wrong place.
- Bar box of a line `[SectionList]` (like Weight of collapsible plan) associated with flashes while an item above is folded open, instead of flashing back to where the previous draw was.
- The name box on the bar (`TitleField` of `[SectionList]`, like the collapsible plan name) is no longer there overflows the value column when the window is so narrow that the label column is less than 120 points: the cell shrinks according to the column.
- Drag swap in list (`SectionRows`): one item is higher than other items, for example the item being opens, now scrolls through lower items. Previously it stopped in place when it touched the beginning or end of the list list, because the list compares the center of the item being dragged; Now compare the top edge when pulling up and the bottom edge when pulling down.

## [1.0.18] - 2026-11-20

### Change

- The enum select box of `[EnumLabel]` opens `ChoiceSearchWindow` like any other select box of the pack RiseOn: has a search box, the currently selected type is pre-filled; Before that is the style selection window by Odin.
- Need Unity 6000.3, the version being used for development: `package.json` records `unity` , so Package Manager does not install the package into the older Unity project.

## [1.0.17] - 2026-11-20

### Added

- `[SectionList]` has `TitleField` (input box for the name of the object containing the list in the title) and `BarField` (a member of the object containing the list, with labels, in the value column on the bar): an element of the list appears as a list with names and values on the bar, like a plan with steps.
- `Section.Foldout(property, ...)` has `titleField`: input box in title, pointing to open arrow.
- `legacy settings issue API (renamed to IssueDescriptor)`: configuration error of the settings page, drawing a warning box with edit button and button **Edit**.
- `SettingsFocus`: move page to a cell (open folded item, scroll to, click on its cell or label); `PlatformFieldUtility.Draw` receives `asset`, `androidPath`, `iosPath` to report its two cells.
- `PackAdapters`, `PackageRow`, `PackageJobs`: version and Install, Update, Uninstall, Update All buttons of a pack's adapters, such as the Package Manager window, so that the pack's settings page is drawn as a line often raises the bar; `PackageJobs` runs each package change one by one.
- `CodeRename`: rename members of a type generated in scripts under `Assets` and package embedded called `Type.ten`; `SettingsFocus.Asset` tells the page which requests are waiting to open the section it folds itself.

### Fix

- List is in an item, but that item is in the line of another list (like an event list in the line of a service), keep its left margin; Before that, it considered itself a list nested directly in a line, so the margin was removed, and The word None of the list is empty and sticks to the edge of the frame.
- Items with tick boxes on the bar (`Toggle` of `[SectionGroup]`, `toggle` of `Section.Foldout`): click the title only folds open, the new square turns on and off; Previously the title was the label of the tick box so click on it both turns on and off and folds open.
- The folded arrow of the field inside `Section` (like a folded Odin class) is inside the frame both inside and outside. Inspector of the component; Previously Inspector's `hierarchyMode` pushed it out to the left.
- `[SectionReference]` of value has no fields to show only bar, remove folded arrow does not open anything.

## [1.0.16] - 2026-11-20

### Fix

- Folding arrow of `Section` (and `[SectionGroup]` foldable or toggleable) is located in the inner bar Inspector of the component; Previously, Inspector turned on `hierarchyMode` so the arrow stuck out to the left.

## [1.0.15] - 2026-11-19

### Added

- General interface for settings and inspector pages of RiseOn packs (Editor): `SettingsPage` (margins and label columns like Player page), `SettingsTree` (Odin tree of asset settings, with Undo and save), `SettingsAssetUtility` (find, create, move asset settings to Resources), `SettingsAssetInspector` (asset inspector only has page open button), `Section` (item has bar, rounded border, folds open with fade of Odin, button and value on bar), `SectionRows` (line of list: striped like list Odin, line is select and tap to select, swap handle and × button in two symmetrical squares), `SectionTabs` (platform tab, slides when changed), `PlatformFieldUtility` (pair of Android, iOS tiles, optional separate on/off button after each box), `HelpBoxUtility` (the alarm box has one or multiple edit buttons), `ScriptUtility`, `SpinnerUtility` (waiting cycle), `PixelUtility`, `HoverUtility`. See [Trang settings](Editor/Utility/README.md#trang-settings).
- Attribute for data layer: `[SectionGroup]` groups members into one item, replace `[FoldoutGroup]`, has `Toggle` for toggle item with tick box on the bar; `[SectionList]` draws a list into items with +, × and drag swaps, list enum is a collection, `New` gives new element its own value; list object receives object drag from Project or Hierarchy to the right place (drop on the bar to the end) and open the selection window object when pressing + (selecting None adds a blank line, or `New` element), `Drop` and `Pick` for list of object wrap types; `[SectionReference]` draws a `[SerializeReference]` that the Editor itself select class into item with script in bar; `[ScriptField]` displays a `Type` as the Script box of component.
- `ChoiceFieldUtility` and drawer for all enums, both Odin and Unity, and for `[ValueDropdown]` of Odin on a value: drop-down open box `ChoiceSearchWindow` replaces system menu and select box of Odin; There is a search box with 11 options, `[Flags]` turns each flag on and off. `ChoiceFieldUtility.Value` for title named value book.
- `DeferredSave`: save assets of the settings page when there are no more text boxes being typed, to type without stopping. `AssetFindUtility`: keep the result `FindAssets` until the project changes.
- `ChoiceSearchWindow.Open`, `OpenToggles` receive `search`: `false` clear search box for short list, arrow keys and Enter still selected.
- `SearchChoice` receives `actionLabel` and `action`: an end-of-line node, including locked lines, like **Install** for pre-installation options; Click to run `action` and close the window, do not select anything.

### Change

- Drop-down of the search window: distance from the field equal to the distance between the two fields; Open then launch comes out immediately, closes and returns even if you click the field again or click to another window. On Editor Windows: corner covers the corner of the field. When retracted, it is still on every window like a menu, so there is no blinking, no title, search box or tab, only list remains.
- Alt+click foldout: item `Section.Foldout(property, ...)` also folds out.
- `Singleton`: two fields are pre-folded *Singleton* items. Warning of `[EnumLabel]` drawn with `HelpBoxUtility`.
- `RectFieldUtility`: enum drawn with `ChoiceFieldUtility`.
- `ForwardAttributesTo`: default set adds attributes about objects, references, numbers, strings, enum, color, `SuffixLabel`; `ListDrawerSettings`/`TableList`/`TableMatrix` only transfers when wrapper wraps the list. Project adds styles to all passing wrappers `ForwardAttributeProcessor.ValueAttributes`/`CollectionAttributes`.

## [1.0.14] - 2026-11-06

### Added

- `SearchChoice.HasNextStep`, `SearchNode.HasNextStep`: line leads to the next list (`Present`, `ShowNext`) shows arrow like folder, right arrow key selects it.

## [1.0.13] - 2026-10-30

### Fix

- Drop-down multi-step selection: clicking on an item opens the next step (`Present`, `ShowNext`) no longer closes the window. The window returns focus to the search box when going to the next step, and the list loses focus at that time is also interpreted as clicking out.
- Drop-down opening or closing: redraw both windows at every step, one more time after the last step, so when stopped there is no longer a gap between the two windows or a cut-out search box. The window only appears at the correct size drawing times after resizing.
- Drop-down opens upwards: removes the extra line under the title line.

## [1.0.12] - 2026-10-29

### Added

- `RectFieldUtility` (Editor): draws the value of one `InspectorProperty` in the given rect, with sign override of prefab and Undo; enum opens drop-down search, `[Flags]` toggles each flag; `Split` divides the value column into two aligned halves.
- `DirectionExt`: unidirectional (`Left`, `Right`, `Up`, `Down`) or `Custom` with one angle in degrees; `ToVector2()` returns vector of length 1. Odin's Inspector draws on a line, angle `Custom` rotate by dragging an arrow next to the number of degrees input box.
- `[AllowGenerics]`: for the type selector of field `[SerializeReference]` including the generic class that Odin cannot deduce the parameters, and build the type by selecting each parameter, nesting deeply as much as you like. Attached to a field, or to a class/interface to apply to all fields of that type. Inherit and write `Accepts` to filter parameters, `GetDisabledReason` to gray out type can be used with reason. The parameters that the field's type determines are already inferred, according to the correct position in the declaration and through variance (`in`, `out`), so only ask for the missing part. All selection steps are in a drop-down `ChoiceSearchWindow`, step change does not close window; Folder arrangement according to `[TypeRegistryItem]` like Odin, the rest according to namespace.
- Search window: `ChoiceSearchWindow` select one of `SearchChoice<T>` built with code, trace directory `/` in path; `SearchNode.AddInFolder` and `SortFoldersFirst` build and arrange trees according to paths; any given window receives `mode`; `SearchWindowMode.DropDown` opens the bottom-mounted drop-down window button, as wide as the button, as high as the number of lines, with title line; `SearchNode.DisabledReason` dim one line with reason and block select it; subclass calls `ShowNext` to go to the next step in the same window. Search matches the folder name above, show the path and highlight the matching text in the results, including folder to slide into; drop-down changes height smoothly and displays fading list; Change tab with effect slip; Waiting screen only appears when building the list for more than 250 ms; `onCanceled` when closed without selection. Drop-down scrolls down from below the button when open and scrolls up when closed; `SearchChoice.FolderIcon` for mail item contains choice a separate icon (like GameObject icon), `AddInFolder` returns the added folder. Pressing the same button again that opened the drop-down will only close it, not reopen it and is not counted as cancellation. `GenericTypePicker.Pick` gets the window title, such as the field name; `ChoiceSearchWindow.Open` gets value is selecting to highlight and scroll to open; `ChoiceSearchWindow.OpenToggles` multi select, each select on disables a checkmarked selection, the window stays open. Drop-down is two concatenated windows: control line (title, search box, tab) and list. Edge control line clinging to opening remains stationary throughout the sequence of steps, only the opposite edge stretches, running out of space just moved; If there isn't enough space under the button, open it up and flip the whole block (search box below, sorted list reverse), neither side is enough then overrides the field. The number of lines should be as high as the number of lines until the end of the screen. If you type and search, it will appear dilates by result number; The scroll bar only appears when the list has stopped and there are still lines. Open the line controls and opens the list, closing is the opposite; Click away or the editor loses focus closes immediately when pressed. `title` is empty, there is no header line; icon columns are only available when there are rows carries the icon (`SearchNode.HasIcon`). `SearchChoice<T>.None()` add blank value selection line, name "Null" when type receives null, "Default" when not.
- Alt+click any foldout in Odin's Inspector to open or fold the entire branch below (`RecursiveFoldoutDrawer`); `InspectorPropertyUtility.SetExpandedRecursively` for DIY drawer.
- *Replace Type* (right-click field `[SerializeReference]`, value `SerRef` or element `ListSerRef`): change the value to another type, keep the field with the same name and child value `[SerializeReference]`, points shared fields to new values. Lists are like check boxes Odin's , has an additional generic class when the field has `AllowGenerics`. `[HideReplaceType]` remove this section field or type cannot be changed by copying the field.

## [1.0.11] - 2026-10-23

### Added

- `CollectionUtility.TryIndexOf`: the Try-pattern form of `IndexOf`, returning `false` instead of `-1` when no item is found: `if (list.TryIndexOf(item, out var index))`.

## [1.0.10] - 2026-10-21

### Change

- Functions of `LogUtility` add prefix `With`: `WithLog`, `WithLogWarning`, `WithLogError`, `WithLogAssertion`, `WithLogException` and versions `With…Format`, read in sentences: `return false.WithLogError("...")`.
- `Singleton` only throws exceptions when registration types do not match, does not log additional duplicate errors.

## [1.0.9] - 2026-10-20

### Change

- `ValueUtility.Exchange` and `StructUtility.Exchange` return the old value instead of output via `out`, like `std::exchange` of C++, should be used in expressions: `current.Exchange(next).Dispose()`.

## [1.0.8] - 2026-10-20

### Added

- `LogUtility`: function set `Debug.Log` (`Log`, `LogWarning`, `LogError`, `LogAssertion`, `LogException` and versions `Format`) written as an extension on the value to be returned. Each log function is like the function of the same name of `Debug` and then return that value, to get rid of it in one line: `return false.LogError("Config is not loaded.");`.
- `ValueUtility.Exchange(ref target, value, out previous)`: assign new value and return old value via `out`, for all models.
- `StructUtility`: extension directly edits struct variables, has `Exchange` called on the variable (`state.Exchange(next, out var previous)`).

### Change

- `RaiseTo` / `LowerTo` moved from `ValueUtility` to `StructUtility`. Extension call (`score.RaiseTo(next)`) does not require repair; static call `ValueUtility.RaiseTo(ref x, y)` changed to `StructUtility.RaiseTo(ref x, y)`.

## [1.0.7] - 2026-10-14

### Change

- The name displayed in Package Manager is `RiseOn Core`, to avoid confusion with another package also named `Utility`.

## [1.0.6] - 2026-09-28

### Change

- `HandleUtility.GetMatrix` / `SetMatrix` are combined into property `HandleUtility.matrix`, like `Handles.matrix`.
- `HandleUtility.DrawRect` puts two colors behind the four corners: `DrawRect(c0, c1, c2, c3, faceColor, outlineColor)`.
- Default thickness of lines `HandleUtility` (`width`, `outlineWidth`) from `1` to `3`.
- The `HandleUtility` line compensates for the alpha that `Handles.DrawAAPolyLine` automatically reduces (to 75%), so the color correct color input.
- `GizmoUtility`: when the joint is sharper than 120°, the outer edge is beveled instead of pulling the point away from the line.

### Added

- `HandleUtility.DrawLine`, `DrawPath`, `DrawWireCircle`, `DrawWireCapsule`: anti-aliasing line does not border, thickness according to screen pixels; circle and capsule have the option `cross` to draw a cross.
- `HandleUtility.DrawRect` receives four-corner `Vector3[]` or `Rect`.

## [1.0.5] - 2026-09-28

### Change

- `HandlesUtility` renamed to `HandleUtility` (GUID file remains the same); The old naming code must be changed accordingly.

### Added

- `HandleUtility.DrawOutlinedLine`, `DrawOutlinedPath`, `DrawOutlinedWireCircle`: line drawn over one line wider than border color, thickness and border in screen pixels, not allocated.
- `GizmoUtility` with the same three functions, drawing with `Gizmos` should follow `Gizmos.matrix` and Gizmos on/off button; borders 1 pixel on each side, folded at an angle at each joint.

## [1.0.4] - 2026-09-26

### Change

- `ToUpperFirst` renamed to `UpcaseFirst`; The old naming code must be changed accordingly.

### Added

- `DowncaseFirst`, `UpcaseLast`, `DowncaseLast`: same family as `UpcaseFirst`, changed case/regular characters starts or ends according to culture invariants.

## [1.0.3] - 2026-09-26

### Change

- `Singleton.duplicateAction` removed `FormerlySerializedAs`: scene and prefab still have the old name `onDuplicate` or `destroyDuplicateTarget` must change the key to `duplicateAction`, otherwise the value will return to default (*Destroy Game Object*).

## [1.0.2] - 2026-09-26

### Change

- Field `onDuplicate` of `Singleton` renamed to `duplicateAction` (Inspector: *Duplicate Action*). Old data can still be read thanks to `FormerlySerializedAs`.

## [1.0.1] - 2026-09-25

### Fix

- Odin Inspector is missing, or define `ODIN_INSPECTOR_4_1` is missing on the selected platform, then project indicates an explicit error from assembly `RiseOn.Core.Requirements` instead of a series of compilation errors. Assemblies using Odin add `defineConstraints: ODIN_INSPECTOR_4_1`.

## [1.0.0] - 2026-09-23

### Added

- `Singleton<T>` / `ISingleton<T>`, accessible via class or interface.
- `Bounds2D`.
- Extension utility class `Utility`, mostly extensions: Vector, Transform, Color, Collection (with double-ended push/pop/peek for `IList<T>`), Random, Object, String (with functions `TagXX()` wrapped in rich text tags), Undo, UnityEvent, Handles, Math, Polygon, Value (`Swap`, `RaiseTo`, `LowerTo`).
- Attribute `EnumLabel` and `ForwardAttributesTo` (requires Odin Inspector).
- Tool Editor: Capture Game View, Find References In Scene BETTER, Replace Component, component/object search window, `InlineEditorImitator`, `PrefabUtility`.
- Search window written with UI Toolkit: list only shows currently visible lines, icon only loads when line appears (`SearchNode.IconLoader`), component tree builds up Every time the domain reloads, the Assets tab results are retained until an asset changes. Search no longer mistakenly matches rich text tags like `color`. Open as aux window like Unity's Select Object window: move with title bar, resize with edge, remember sizes according to each type of window. Style is in `SearchWindow.uss`, color according to Unity theme.
- Fuzzy search using Unity Search's `FuzzySearch` and ranking results: match on name (`SearchNode.SearchName`) matches before the path, the word matches exactly before the prefix.
- `ObjectSearchWindow` pre-paints the value being assigned (`current`), remembers the tab according to filter style, writes style on asset line, shows sub-asset by its name, scans child components in the prefab, and lists GameObject when filtering `GameObject` or `Object`.
- `ComponentSearchWindow` only lists Unity Add Components for mounting, sorted by folder of menu Component.
