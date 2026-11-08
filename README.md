# SpireFriends

Friendly Frog is an Uncommon multiplayer relic. Every other combat that offers a card reward, it appends one additional choice to each eligible combat card reward. You still select only one card.

The bonus comes from the owner's character pool plus the colorless pool, filtered to multiplayer-only cards. Ordinary choices are not modified. It respects unlocks, uses the game's reward RNG and upgrade rules, and avoids cards already offered. An empty eligible pool adds nothing instead of crashing. The relic is not naturally offered in singleplayer or after the same late-run cutoff as Lasting Candy.

Version 0.1.1 groups Common and Uncommon bonus candidates together with equal weight per eligible card. The original base Rare chance is retained, and boss bonus cards remain Rare when eligible Rares exist. With no Common multiplayer cards installed, the non-Rare bucket simply contains Uncommons. This only affects the bonus slot. If the selected bucket is empty, the other eligible bucket is used.

The counter starts at zero and persists in saves. The first eligible combat advances it to one; the second adds the bonus and advances it back to zero on the display. As with Lasting Candy, separate reward packs from one combat do not count as separate combats. Friendly Frog retains its bonus eligibility when Driftwood rerolls an existing reward. Other relics retain their native reroll behavior.

## Build and install

Close the game, then run `dotnet publish SpireFriends.csproj` from this folder. The configured template copies the DLL, manifest and PCK into the game's mods/SpireFriends directory. Restart the game after publishing.

Built against STS2 v0.111.0 and BaseLib 3.4.7, using MegaDot 4.5.1-m.14. Friendly Frog uses original AI-generated frog artwork. Its internal ID is SPIREFRIENDS-FRIENDLY_FROG as of v0.1.3. Earlier test saves containing PARTY_FAVOR are not migrated; start a fresh test run. Tentlet was added in v0.2.0. Its v0.2.2 artwork is an AI-generated variation referencing Mega Crit's Miniature Tent icon, with a teal stitched patch.

## In-game test

Start a disposable multiplayer run with the same mod and BaseLib installed for all players. Open the developer console with the backtick/tilde key and enter:

    relic add SPIREFRIENDS-FRIENDLY_FROG
    relic add LASTING_CANDY

Add both before the first combat so their counters align. After the first fight, expect the usual choices. After the second, expect five choices: three regular cards, one Power from Lasting Candy and one multiplayer card from Friendly Frog. Choosing any card should close that reward normally; skipping should still work.

Check each card can be hovered, inspected, clicked and selected with a controller. Repeat at your normal resolution and UI settings. Check each relic acquired first, offset counters, multiple card rewards, Driftwood rerolls, save/resume and a client owning the relic. Do not expect the relic's effect in singleplayer.

## Automated tests

The Tests folder contains a separate headless Godot integration project using the installed game assembly. It does not run an online session or render the reward screen. Run from this project folder:

    dotnet build SpireFriends.csproj
    dotnet build Tests/Integration.csproj
    & 'D:\# Slay the Spire modding stuff\MegaDot_v4.5.1-stable_mono_win64_console.exe' --headless --path ./Tests --log-file ./Tests/test-results.log

The suite covers all five characters, normal/elite/boss rewards, both relic acquisition orders, repeated seeds, card uniqueness, multiplayer/colorless filtering, ordinary-pool isolation, reroll eligibility, saved counter serialization, empty filters, other-player/event exclusions, and counting once per combat reward set. Version 0.1.1 passed 12,104 checks. A 1,000-seed regression comparison between no-Common and lone-Common pools produced identical selections; the simulated lone Common appeared 94 times, rather than monopolizing the Common roll. Same-seed checks are not a substitute for a live multiplayer desync test.

Visual layout and real network play still require in-game verification. The native card reward screen is retained; no UI patch is applied.


## Tentlet (v0.2.1)

An Uncommon shared-pool relic offered only in multiplayer. Once per Rest Site, Mend without spending your action. Use Mend before or after Rest, Smith, or another normal action. A normal action first leaves only Mend available; Mend first leaves the normal actions available. Skipping the free Mend is allowed.

    relic add SPIREFRIENDS-TENTLET

Add the relic before entering a Rest Site. Cancel targeting to verify that Mend remains available; then Mend a wounded teammate and verify normal healing and that Rest/Smith remain available. Mend should disappear after successful use. Take a normal action and leave. Repeat with the client owning Tentlet, both players owning it, and at the next Rest Site.

The implementation uses the game's existing rest-site hook and synchronized choice history. It leaves native healing, targeting, and network messages intact. A targeted Harmony patch preserves the existing Mend option during successful-action cleanup, before completion is signaled. No extra persistent counter is needed. Miniature Tent retains its native extra choices. Headless tests exercise the game's actual RestSiteSynchronizer choice/removal/completion pipeline with simulated selection results, covering canceled Mend, once-per-site use, next-site reset, owner isolation, two owners, normal actions, and relic serialization. Version 0.2.1 passed 12,136 total checks, including Friendly Frog regressions. The new tests also cover Smith/Rest first, canceling the remaining Mend, non-owner behavior, and Miniature Tent compatibility. Live multiplayer targeting/healing and campfire UI still require in-game verification. Harmony tests require MegaDot to use .NET 9 rather than rolling forward to .NET 10.
## Loot Goblin (v0.3.0)

Common, shared pool, multiplayer only. Doubles the owner's normal chest gold payout, after the normal base roll and Poverty rounding. Ordinary gold sources and Spoils Map quest gold are not doubled. Existing gold-gain modifiers and empty-chest restrictions still apply.

    relic add SPIREFRIENDS-LOOT_GOBLIN

Own Loot Goblin before opening/selecting a chest. If the owner and another player choose the same relic, both get that relic. If two or more non-owners choose it, only those non-owners play rock-paper-scissors; each Loot Goblin owner receives an independent copy. Uncontested picks, skipping, and consolation prizes retain their usual rules. Copy recipients never receive an additional consolation prize. Multiple Loot Goblin owners are supported. Choosing Loot Goblin from this chest does not retroactively apply its effects to the same chest.

A green label on an affected choice identifies Loot Goblin voters by player slot (P1/P2/etc.) and says their copy does not contest your pick. Native RPS and acquisition are retained. Copy recipients bypass the hand-grab animation so two hands never try to move the same displayed relic, but receive a separately instantiated relic through the normal acquisition path.

Loot Goblin uses original AI-generated goblin-and-gold artwork as of v0.3.1. The user verified the v0.3.0 effect in two- and three-player sessions. Test with two players picking the same relic, three players picking the same relic, everyone picking different relics, two owners picking the same relic, and skips. Verify inventories on every peer, the green vote label, award animations, and room exit. Headless tests passed 18,534 checks in v0.3.0, including 2-4-player ownership/voting combinations, deterministic replay, comparison with native allocation, chest/non-chest gold, and all prior relic regressions. The live UI and network session remain to be verified in game.
## Localization (v0.4.0)

Includes names, descriptions, flavor text, and Loot Goblin's copy notice in all 16 languages supported by the installed game: English, German, Latin American Spanish, European Spanish, French, Indonesian, Italian, Japanese, Korean, Polish, Brazilian Portuguese, Russian, Thai, Simplified Chinese, and Traditional Chinese. Tentlet uses the official localized Mend option name. The copy notice uses LocString substitution and the game's locale-aware MegaLabel with wrapping and automatic sizing.

Translations are AI-authored; native-speaker review is welcome. JSON keys, Unicode integrity, formatting tags and the Players placeholder are validated by Tests/ValidateLocalization.ps1. In-game layout and linguistic quality have not been reviewed in every language. Internal relic IDs remain unchanged. The Workshop listing is separate from in-game localization.
## Ball cards (v0.6.0)

Ball Party is a Rare colorless multiplayer Power costing 3 (2 upgraded). It gives every living player The Ball. Each time someone plays a Ball, every other Ball gains 5 damage per Ball Party stack. The played Ball retains its native increase (10, or 15 upgraded).

Split My Balls is a Rare colorless multiplayer Power costing 2 energy, including when upgraded. It gives its user The Ball (The Ball+ when upgraded). Whenever anyone plays a Ball, each stack creates one native clone after damage growth and Ball Party resolve. Every clone independently chooses a random living player other than CardPlay.Player and enters that player's draw pile at a random position. The original Ball's destination is unchanged. If there is no eligible recipient, no clone is created. Entering a pile does not itself trigger more copies.

Both Powers leave combat after being played. Playing additional copies stacks their effects. Split My Balls has dedicated card art and a matching Power icon showing The Ball splitting into two copies.

Console commands during a disposable multiplayer combat:

```text
card SPIREFRIENDS-SPLIT_MY_BALLS
card SPIREFRIENDS-BALL_PARTY
```

Append `Deck` to add a card to the issuing player's permanent deck. `upgrade N` upgrades the hand card at zero-based position N.

Validation: 22,651 headless regression checks passed, including 2/3/4 players, 1/2/3 copy stacks, seeded recipients, actor exclusion after original ownership changes, native clone damage/upgrades, Ball Party credit inheritance, dead recipients, and leader death. These checks exercise copy creation and hooks; a live multiplayer run is still needed to check network synchronization, draw-pile animation and the initial card-grant UI.

## Ballanced Diet (v0.7.0)

Rare colorless multiplayer Power. Costs 2 energy before and after upgrading. Gives its user The Ball (The Ball+ when upgraded). For the rest of combat, anyone who plays The Ball draws 1 card per Ballanced Diet stack and gains 1 energy per upgraded stack. Mixed normal/upgraded copies track draw and energy separately. The effect is tracked by a hidden per-player power. The Ball's combat description displays the current draw and energy bonuses; only the actor's instance triggers, using CardPlay.Player rather than the Ball's current owner. Native draw and energy commands retain the game's normal restrictions and modifiers. Its dedicated artwork combines The Ball with the cyan heartbeat motif and purple background from Adrenaline.

Spawn during combat with `card SPIREFRIENDS-BALLANCED_DIET`. Append `Deck` for the issuing player's permanent deck; `upgrade N` upgrades a hand card at zero-based position N.

Validation: 23,563 headless checks passed. New tests capture the native draw/energy command calls to verify amounts and player routing across 2-4 players and mixed stack counts, plus generated Ball upgrades, cost, Power consumption, repeat plays, non-Ball exclusion, and independent cloned state. Live multiplayer testing is still required for actual draw/energy execution, UI and synchronization.


Version 0.7.1 hides Ballanced Diet's buff icon and appends localized draw/energy lines to combat copies of The Ball. Descriptions read the current owner's live power amounts, so generated/cloned cards need no saved text and deck/collection cards stay unchanged. In-hand cards refresh when the Power's stacks change or it is removed. 23,592 headless checks passed, including native description formatting in all 16 languages and unchanged effect routing.

## Fax Machine (v0.16.0)

Rare multiplayer-only relic. Adds Fax to campfires: select a card from a teammate's deck and gain an independent copy in your own deck, preserving upgrades and enchantments. Quest cards are excluded, matching the base game's duplication restriction. Each campfire offers Fax once. The first successful Fax in the run is free; later uses consume the normal campfire action. Canceling spends neither the action nor the saved charge. The relic counter shows the remaining free use. An unused free Fax remains available after Rest, Smith, or Lift, and coexists with Tentlet and Miniature Tent.

Choices are independent snapshots taken when the campfire opens so teammates' simultaneous Smith/Fax choices cannot change selection indexes or copied values across peers. The original card is never removed. The action uses the native synchronized card-selection and deck-add commands. Includes all 16 supported languages and a generated transparent fax-machine icon, also used for the campfire button.

Spawn with `relic add SPIREFRIENDS-FAX_MACHINE` before entering a campfire. Live multiplayer testing is still needed for the custom button, picker and synchronization. The headless suite passed 33,405 checks, including actual copying, upgrades, cancellation, saved charges, action order, 2-4 players/all seats, empty teammate decks and interactions with the other campfire relics. Source art and generation prompt are saved in the workspace outputs directory.

Version 0.16.1 adds the native Back button to Fax's simple card grid (the native simple grid ignores Cancelable). Cancel resolves an empty synchronized selection without spending the action or charge. Back is disabled when the picker is covered by another overlay. All teammates' cards appear together; there is no separate teammate picker. 33,411 integration checks passed; live button presentation still requires in-game verification.

Version 0.16.2 replaces Fax's combined teammate grid with Mend-style synchronized targeting for 3+ players. Two-player games open the sole teammate's cards directly. Native mouse/controller targeting supports campfire characters and teammate portraits, excluding self and teammates without eligible cards. Canceling the arrow or using Back in the card grid preserves the action/free charge. 33,452 integration checks passed, including all target seats, self rejection, cancellation and 2-player auto-selection. Live arrow, controller and network UI testing remains.

Version 0.16.3 keeps live teammate card references and refreshes visible Fax cards after upgrades. Confirmation freezes the selected card into its serialized state inside the button handler, then sends a MutableCard player choice to every peer. Upgrades observed before confirming Fax are included; subsequent changes never affect the copy. This supersedes the campfire-entry snapshots documented above. Back/cancel remain free. 33,488 headless checks passed, including upgrading during selection, later-change isolation and native player-choice serialization round trips across 2-4 players. In-game visual refresh and simultaneous multiplayer confirmation still need live testing.

## Ball potions and Crusty Bagel (v0.17.0)

Ball in a Jar is a Common combat potion that auto-plays a normal The Ball against the selected enemy. The Ball uses its normal card-play hooks and teammate draw-pile destination.

Powerball Cocktail is an Uncommon combat potion. Choose one of three distinct, seeded choices from the four Ball Powers. The chosen Power enters the targeted player's hand and costs 0 this turn; its normal cost returns next turn. Like the native Power Potion, it can target the user or a teammate.

Crusty Bagel is a Neow relic that permanently adds one normal The Ball to the owner's deck when obtained. It joins Neow's positive-choice pool, preserving the normal three choices and seeded selection. It has no per-combat grant. All three new items are multiplayer-only and include transparent artwork and all 16 localization tables.

Validation: 34,293 headless checks passed. New checks cover 2-4 players, potion ownership and enemy targeting, native Ball autoplay dispatch and passing, all four Power choices, deterministic selection, skipping, temporary cost expiry, deck grant, serialization, and actual Neow selection with solo exclusion. Native card execution and multiplayer UI/network presentation still need a live test. Tooltip rendering is isolated in the headless Neow tests.

Console commands:
```
potion SPIREFRIENDS-BALL_IN_A_JAR
potion SPIREFRIENDS-POWERBALL_COCKTAIL
relic add SPIREFRIENDS-CRUSTY_BAGEL
```
