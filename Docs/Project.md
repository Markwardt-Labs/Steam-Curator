# Project

Documentation for this repository's own tooling and workflow.

## Scripts

`Scripts/` holds file-based C# apps (`dotnet run Scripts/<Name>.cs`, from the root) and tasks for
automated repository actions. Only what a developer runs by hand is in the folder itself; what
those are built from is in `Scripts/Support/`.

- `Scripts/Publish.cs` - cuts a release (see Publishing below). A manual, human-only action.
- `Scripts/Run.cs` - runs the app locally.

## Descriptor benchmark

`Tests/src/Integration/DescriptorBenchmark.cs` tells whether a change to how trees are made has made recommendations
better or worse, on a real library. Tests never run it unless asked, as it spends the subscription of the signed in AI
tool, about sixty requests a run:

```sh
STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator dotnet test Tests/Tests.csproj --filter FullyQualifiedName~DescriptorBenchmark -- xUnit.Explicit=only
```

It works on a copy of the database. Each run hides some verdicts, makes a tree from the rest both the earlier way (from
names, verdicts and tags) and the current one, has the hidden games and others described by each, and measures how
often a hidden wanted game is placed above a hidden unwanted one: by the appraised games most like it, and by the
ranker from groups of liked games that share tags. Store tags alone and the current tree without its links are measured
beside them. Runs differ by chance, so compare means over several. `STEAMCURATOR_BENCHMARK_RUNS`, `_HIDDEN`, `_TRAINING`
and `_REPORT` change what is done, and the report and the trees are written beside each other.

## Seed benchmark

`Tests/src/Integration/SeedBenchmark.cs` tells how well seed groups find and rank games. It makes groups of four loved
games that belong together, some by store tags and some by descriptors, as either alone would favor itself. Each game of
a group is hidden in turn, along with a quarter of the other verdicts, and the app's own search and ordering are run
from the other three. It reports whether the hidden game is found and how high it is: by store tags alone, with the
description cut that three groups once shared, with a group's own cut, and after looking further from the best matches.

```sh
STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator dotnet test Tests/Tests.csproj --filter FullyQualifiedName~SeedBenchmark.Measures -- xUnit.Explicit=only
STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator dotnet test Tests/Tests.csproj --filter FullyQualifiedName~SeedBenchmark.Tunes -- xUnit.Explicit=only
```

The first spends the subscription, a request for every ten games not yet described. What it reads and has described is
kept in `~/.cache/steamcurator-benchmark`, so the second tries other weights at no cost, one weight at a time, keeping a
change only where it helps both halves of the groups. Descriptions are kept by tree: a changed tree starts over.
`STEAMCURATOR_BENCHMARK_GROUPS` (6 of each kind), `_REQUESTS` (400), `_SEEDS` (app ids of a group to list suggestions
for), `_CACHE` and `_REPORT` change what is done.

## Rating benchmark

Hiding games tells only whether known ones come back, not whether unfamiliar suggestions are any good, which
`Tests/src/Integration/RatingBenchmark.cs` asks the user. Its first test writes a page of what several ways of weighing
put at the top of each group, mixed and unlabeled, to be marked `Yes` or `No` in a browser. The second scores by the
marks those ways and each weight moved on its own, at no cost. A group's added games must be ones the user means to be
alike: games picked by likeness of tags or descriptors can make a group with no theme, and marks on it say nothing.

```sh
STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator STEAMCURATOR_BENCHMARK_RATED="Name=id,id;Other=id" STEAMCURATOR_BENCHMARK_PAGE=~/rate.html dotnet test Tests/Tests.csproj --filter FullyQualifiedName~RatingBenchmark.Writes -- xUnit.Explicit=only
STEAMCURATOR_BENCHMARK=~/.local/share/SteamCurator STEAMCURATOR_BENCHMARK_MARKS=~/Downloads/steam-curator-marks.txt dotnet test Tests/Tests.csproj --filter FullyQualifiedName~RatingBenchmark.Scores -- xUnit.Explicit=only
```

## Publishing

Run `Scripts/Publish.cs` locally to cut a release:

1. It prompts for the version to publish (e.g. `1.2.3`) - `App/App.csproj` carries no `<Version>` of its
   own, so this is what actually gets built and published.
2. It creates the GitHub Release (and its underlying tag) for that version locally via `gh release
   create` - done locally because a repo ruleset blocks the default `GITHUB_TOKEN` from creating tags.
3. It dispatches `build.yml`'s `workflow_dispatch` trigger with the version as input. The workflow
   verifies the dispatcher has Admin permission on the repo, refuses to run from anything but `main`,
   publishes self-contained single-file executables for Windows and Linux (x64), and uploads them alongside
   `THIRD-PARTY-NOTICES.txt` as release assets.
4. It waits for that run to finish, rolling the release/tag back if the workflow fails, so a failed
   publish never leaves one behind. If it can't confirm the run happened at all, it leaves the release
   in place instead, rather than risk deleting one that's still running.

## Workflows

- `.github/workflows/build.yml` - builds, verifies formatting (`dotnet format --verify-no-changes`,
  never applies fixes), and runs tests on every push/PR to `main`; its `publish` job (see Publishing
  above) only runs on `workflow_dispatch`, gated on the dispatcher having Admin permission on the repo
  and the run being on `main`.
- `.github/workflows/codeql.yml` - CodeQL security analysis on push/PR to `main` and a weekly schedule.
