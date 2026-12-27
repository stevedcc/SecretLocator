# SecretLocator

A .NET library that finds secrets in structured configuration (YAML, Helm values, JSON) and reports exactly where they
are. What happens to them is up to the program that uses it.

- **Exact places.** Every key, value and comment comes with its key path, line, column and span in the text, so a host
  can replace a value without rewriting the rest of the file.
- **Reasons.** Each judgement names the rules that matched, and why a value was kept in place or left alone.
- **No values in output of its own.** `ToString()` of its types prints places and reasons, never the text it judged.
- **No I/O.** It takes text or bytes, never a path, and has no command line.
- **Trimming and NativeAOT.** The analysers run in every build. The one dependency is YamlDotNet, its low-level parser only.

It was written for [tswap](https://github.com/stevedcc/TokenSwap)'s `extract` command, and its history comes from there:
numbers such as `#580`, and the briefs that comments name, are tswap's.

## Use

```csharp
using SecretLocator;

var result = SecretScan.Judge(text, InputFormat.Yaml, DetectionRules.BuiltIn);
if (result.Failure is { } failure)
    Console.WriteLine($"not read: {failure.Reason} at line {failure.Line}");
foreach (var found in result.Scalars.Where(s => s.Judgement.IsItem))
    Console.WriteLine($"{KeyPathText.Canonical(found.Scalar.Path)}, line {found.Scalar.Line}: {found.Judgement.Action}");
```

- `Judgement.Action` is `Converted` for a secret that can be replaced where it stands, `LeftInPlace` for one that can't
  (`Judgement.Reason` says why), and `Suspicious` for one a person should look at.
- `Scalar.Start` and `Scalar.End` count UTF-16 code units for YAML and bytes for JSON.
- `SecretScan` judges each value from its own text. `RunScan.JudgeRepeats` then judges again the values that repeat one
  already found, or one the host already knows.
- `DetectionRules` takes extra key words, exclusions and the longest value the host can store. `HostReferences` lets a
  host recognise the references it writes in place of a secret.

[The decision table](docs/secretlocator-decision-table.md) has the rules for one value, in the order they apply.

## Build and test

Needs the .NET SDK that `global.json` names. It targets .NET LTS releases only: `net10.0` now.

```
dotnet test SecretLocator.slnx
```

- The tests compare the public surface with `SecretLocator.Tests/SecretLocator.PublicApi.txt`, and the decision table's
  document with the code. A change to either shows up in the diff.
- Package versions are exact, and each project has a `packages.lock.json`. After changing a package, commit the updated
  lock files; CI doesn't update them.

## Licence

[MIT](LICENSE)
