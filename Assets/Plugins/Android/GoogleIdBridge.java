package com.rushingtech.ironhorsefrontier;

import android.app.Activity;
import android.os.Bundle;
import android.os.CancellationSignal;

import androidx.core.content.ContextCompat;
import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

/**
 * Optional Sign in with Google for Ironhorse Frontier (Game/Platform/GoogleLink.cs): shows Google's own sheet
 * through Android's Credential Manager and hands back the ID token it returns. The game reads one thing from it,
 * Google's opaque id for the account, so purchases can follow the player to another device.
 */
public final class GoogleIdBridge {
    /** Implemented in C# (AndroidJavaProxy). Called on the main thread of the app, not Unity's. */
    public interface Listener {
        void signedIn(String idToken);
        void notSignedIn(boolean cancelled);
    }

    private final Activity host;
    private final String serverClientId;

    public GoogleIdBridge(Activity host, String serverClientId) {
        this.host = host;
        this.serverClientId = serverClientId;
    }

    public void ask(final Listener listener) {
        host.runOnUiThread(() -> {
            try {
                GetCredentialRequest request = new GetCredentialRequest.Builder()
                    .addCredentialOption(new GetSignInWithGoogleOption.Builder(serverClientId).build())
                    .build();
                CredentialManager.create(host).getCredentialAsync(host, request, new CancellationSignal(),
                    ContextCompat.getMainExecutor(host),
                    new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                        @Override public void onResult(GetCredentialResponse response) {
                            String token = null;
                            try {
                                Bundle data = response.getCredential().getData();
                                if (GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(response.getCredential().getType()))
                                    token = GoogleIdTokenCredential.createFrom(data).getIdToken();
                            } catch (Exception ignored) { }
                            if (token != null) listener.signedIn(token); else listener.notSignedIn(false);
                        }

                        @Override public void onError(GetCredentialException error) {
                            listener.notSignedIn(error instanceof GetCredentialCancellationException);
                        }
                    });
            } catch (Throwable unavailable) {
                listener.notSignedIn(false);
            }
        });
    }

    /** Sign out: Android forgets which Google account the game used, so the next sign-in shows the chooser again. */
    public void forget() {
        host.runOnUiThread(() -> {
            try {
                CredentialManager.create(host).clearCredentialStateAsync(new ClearCredentialStateRequest(), new CancellationSignal(),
                    ContextCompat.getMainExecutor(host),
                    new CredentialManagerCallback<Void, ClearCredentialException>() {
                        @Override public void onResult(Void done) { }
                        @Override public void onError(ClearCredentialException error) { }
                    });
            } catch (Throwable ignored) { }
        });
    }
}
