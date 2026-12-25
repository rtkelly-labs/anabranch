# Fuzz regressions

One directory for each fuzz target, named as in `FuzzTests.Targets`. Every file in it is an input that once broke
the target; `FuzzTests.EveryRegressionStillHolds` runs them all on every test run. When the fuzzer fails it writes
the input to the directory `OXBOW_FUZZ_CRASHES` names: fix the bug, then move that file here. A file has one line for
each text the target takes (`keyed-merge` takes three), escaped as `\n` and `\uXXXX`.
