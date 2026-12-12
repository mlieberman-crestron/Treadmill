# Building the iPad app without a Mac

The **iOS TestFlight** workflow (`.github/workflows/ios-testflight.yml`) does the whole build in GitHub Actions:

1. A Linux runner uses Unity to export an Xcode project.
2. A macOS runner archives it with Xcode, signs it with Apple's cloud signing, and uploads it to TestFlight.

You then install it on the iPad from the TestFlight app.

This workflow has not had a real run yet, because it needs the accounts below. Expect to fix a detail or two on the first run.

## One-time setup

### 1. Unity licence (free, about 10 minutes)

The build needs a Unity licence file from your own PC.

1. Install Unity Hub on the Windows PC and sign in with your Unity account.
2. In Unity Hub, open **Preferences > Licenses > Add** and choose **Get a free personal license**.
3. Find the file `C:\ProgramData\Unity\Unity_lic.ulf` and open it in Notepad.

Add three **repository secrets** (GitHub repo > Settings > Secrets and variables > Actions > Secrets):

| Secret | Value |
| --- | --- |
| `UNITY_LICENSE` | The whole contents of `Unity_lic.ulf` |
| `UNITY_EMAIL` | Your Unity account email |
| `UNITY_PASSWORD` | Your Unity account password |

GameCI's own guide is at <https://game.ci/docs/github/activation>.

### 2. Apple Developer account

Once the Apple Developer Program enrolment is approved ($99 a year):

1. **Team ID.** Go to <https://developer.apple.com/account>, open **Membership details**, and copy the 10-character Team ID.
2. **Bundle ID.** Under **Certificates, Identifiers & Profiles > Identifiers**, add an App ID with an explicit bundle ID you choose, for example `com.yourname.treadmillhike`. No extra capabilities are needed.
3. **App record.** In <https://appstoreconnect.apple.com>, open **Apps > + > New App**, choose iOS, and pick that bundle ID. The name must be unique on the App Store, so something like "Treadmill Hike (yourname)" is fine for testing.
4. **API key.** In App Store Connect, open **Users and Access > Integrations > App Store Connect API**, and generate a team key with the **Admin** role. Download the `.p8` file (you can only download it once) and note the Key ID and the Issuer ID shown on that page.

Add three more **repository secrets**:

| Secret | Value |
| --- | --- |
| `APPSTORE_KEY_ID` | The Key ID of the API key |
| `APPSTORE_ISSUER_ID` | The Issuer ID from the same page |
| `APPSTORE_P8` | The whole contents of the `.p8` file, including the BEGIN and END lines |

And two **repository variables** (same page, **Variables** tab):

| Variable | Value |
| --- | --- |
| `APPLE_TEAM_ID` | Your 10-character Team ID |
| `IOS_BUNDLE_ID` | The bundle ID you registered |

No certificates or provisioning profiles are needed. Apple creates and holds the distribution certificate ("cloud signing"), which is why the API key needs the Admin role.

## Running a build

- GitHub repo > **Actions > iOS TestFlight > Run workflow**. Untick **Upload to TestFlight** to check that the app builds before the Apple account is ready; that needs only the Unity secrets.
- Or push a tag such as `v0.1.0`.

A first build takes roughly 30 to 45 minutes. Later ones are faster because Unity's `Library` folder is cached.

After the upload, the build shows in App Store Connect under **TestFlight** within about 15 minutes. Add yourself as an internal tester there, install the TestFlight app on the iPad, and the build appears in it.

## If a build fails

| Symptom | Likely cause |
| --- | --- |
| "Missing repository secrets" | A secret or variable above is not set. |
| Unity step fails during activation | The licence file is from a different Unity account than `UNITY_EMAIL`, or was copied incompletely. |
| Export fails with "No profiles for ..." or "bundle identifier" errors | `IOS_BUNDLE_ID` does not match the App ID registered in step 2, or the API key is not Admin. |
| Upload fails with "No suitable application records were found" | The app record from step 3 does not exist yet. |
| Upload fails with "bundle version must be higher" | Run the workflow again; the build number is the workflow run number. |
