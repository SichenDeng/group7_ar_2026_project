# Online handwriting recognition (MyScript Cloud)

**Recognize** sends the handwritten formula to MyScript Cloud. This works for both the whiteboard and the desktop handwriting pad. MyScript returns LaTeX. `LatexFormula` converts the LaTeX into the app's formula syntax. The result is put in the editable preview, and the surface changes only after you select **Plot**.

Online recognition reads fractions, roots (`\sqrt`, `\sqrt[n]`), superscripts, `sin`, `cos`, `tan`, their inverses, `ln`, `log` and `log_b`, `exp`, `|x|`, and `π`.

If the request fails, the offline template recognizer takes over. This happens when there is no network, the request times out, or MyScript rejects the keys or the quota is used up. The status line gives the reason.

## Keys

The keys are not in the repository. To turn online recognition on:

1. Sign in at <https://developer.myscript.com> and create a **Cloud** application. You need to provide a card only if you want more than the free monthly quota.
2. Create `Assets/_Project/Resources/MyScriptKeys.json`:

   ```json
   {
     "applicationKey": "your-application-key",
     "hmacKey": "your-hmac-key"
   }
   ```

Git ignores this file. Without it, the app uses only the offline recognizer.

Builds include the file, so the keys can be extracted from an APK. Use the keys for demos only, and regenerate them in the MyScript dashboard if an APK is shared.

## Notes

- Endpoint: `POST https://cloud.myscript.com/api/v4.0/iink/batch`, `contentType: "Math"`, `Accept: application/x-latex`. Requests are signed with HMAC-SHA512 of the body, using `applicationKey + hmacKey` as the key.
- Ink is flipped to y-down and scaled so that a typical symbol is about 60 px, so board ink in metres and pad ink in pixels work the same way.
- Each **Recognize** uses one request from the free monthly quota.
- Player Settings require the Android INTERNET permission (`ForceInternetPermission: 1`) for the Quest build.
