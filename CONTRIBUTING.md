# Contributing to GTA K Mode

Use a fork and a short branch based on `main`. Keep each pull request focused on one user-visible change. Include instructions for reproducing the issue and describe your test results.

## Build and test on Windows x64

```powershell
.\tests\Run-Tests.ps1
.\Build.ps1 -Package
```

The default test run stays offline. Use `-Network` only when checking the public release feeds. Run tests from a separate checkout. Keep games closed when validating settings changes. The test scripts read available local settings and use copies in ignored folders.

- Use test fixtures and dummy processes for close, restore and crash behavior. Never require game files for the basic test suite.
- Keep new release providers on fixed HTTPS origins. Verify fresh publisher metadata, approved paths and package versions. Test failed replacements and recovery with fixtures.
- Show unavailable measurements clearly. Keep generated frames separate from measured frame times.
- Check both windowed and full-screen renders, and verify controller access for new buttons.
- Review your changes for personal paths, Wi-Fi profiles, game saves, logs, tokens and third-party binaries. Only attach redacted screenshots and reports.

For a regular bug report, [open an issue](https://github.com/SheikhMamoonIjaz/gta-k-mode/issues) with your app version, launcher name and steps to reproduce. For a sensitive issue, contact the maintainer privately before publishing any details.
