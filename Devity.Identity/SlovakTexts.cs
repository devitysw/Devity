namespace Devity.Identity;

internal static class SlovakTexts
{
    public static readonly Dictionary<string, string> All = new()
    {
        // Logging in
        ["Email"] = "E-mail",
        ["Password"] = "Heslo",
        ["Invalid login attempt."] = "Nesprávny e-mail alebo heslo.",
        ["Authenticator code"] = "Kód z aplikácie",
        ["Invalid authenticator code."] = "Nesprávny kód z aplikácie.",
        ["Recovery code"] = "Záložný kód",
        ["Invalid recovery code."] = "Nesprávny záložný kód.",
        ["Your account could not be loaded. Please log in again."] = "Váš účet sa nepodarilo načítať. Prihláste sa znova.",
        ["Please confirm your email address first."] = "Najprv potvrďte svoju e-mailovú adresu.",

        // Registration
        ["Confirm password"] = "Heslo znova",
        ["Registration is closed."] = "Registrácia je uzavretá.",
        ["The external login did not work. Please try again."] = "Externé prihlásenie sa nepodarilo. Skúste to znova.",
        ["Confirm your email"] = "Potvrďte svoj e-mail",
        ["Your account was created, but the confirmation email could not be sent. Please ask for a new one."] = "Účet je vytvorený, ale potvrdzovací e-mail sa nepodarilo odoslať. Vyžiadajte si nový.",
        ["We have sent you an email. Open the link in it to confirm your account."] = "Poslali sme vám e-mail. Účet potvrdíte otvorením odkazu v ňom.",
        ["If this address is waiting for confirmation, we have sent an email to it."] = "Ak táto adresa čaká na potvrdenie, poslali sme na ňu e-mail.",
        ["This app can't send emails."] = "Táto aplikácia nevie posielať e-maily.",
        ["This confirmation link is not valid or has expired."] = "Tento potvrdzovací odkaz je neplatný alebo mu vypršala platnosť.",
        ["Thank you for confirming your email."] = "Ďakujeme za potvrdenie e-mailu.",
        ["Confirm your new email"] = "Potvrďte svoj nový e-mail",
        ["Your email address has been changed."] = "Vaša e-mailová adresa je zmenená.",

        // Forgotten password
        ["This app can't send emails, so you can't reset your password here."] = "Táto aplikácia nevie posielať e-maily, preto si tu heslo nemôžete obnoviť.",
        ["Reset your password"] = "Obnovenie hesla",
        ["This link is not valid or has expired."] = "Tento odkaz je neplatný alebo mu vypršala platnosť.",
        ["Your password has been changed."] = "Vaše heslo je zmenené.",
        ["New password"] = "Nové heslo",

        // Account settings
        ["Phone number"] = "Telefónne číslo",
        ["Your profile has been updated."] = "Váš profil je uložený.",
        ["New email"] = "Nový e-mail",
        ["Your email is unchanged."] = "Váš e-mail zostal rovnaký.",
        ["We have sent an email to your new address. Open the link in it to finish the change."] = "Na novú adresu sme poslali e-mail. Zmenu dokončíte otvorením odkazu v ňom.",
        ["We have sent you an email. Open the link in it to confirm your address."] = "Poslali sme vám e-mail. Adresu potvrdíte otvorením odkazu v ňom.",
        ["The email could not be sent. Please try again later."] = "E-mail sa nepodarilo odoslať. Skúste to znova neskôr.",
        ["Current password"] = "Súčasné heslo",
        ["Your password has been set."] = "Vaše heslo je nastavené.",

        // Two-factor authentication
        ["This browser is forgotten. Logging in here will ask for a code again."] = "Tento prehliadač sme zabudli. Pri prihlásení tu budeme kód žiadať znova.",
        ["Two-factor authentication is off."] = "Dvojfaktorové overenie je vypnuté.",
        ["Verification code"] = "Overovací kód",
        ["The verification code is not valid."] = "Overovací kód je nesprávny.",
        ["Your authenticator app is set up."] = "Overovacia aplikácia je nastavená.",
        ["You have new recovery codes."] = "Máte nové záložné kódy.",
        ["The key was reset. Set up your authenticator app with the new one."] = "Kľúč je resetovaný. Nastavte si overovaciu aplikáciu s novým kľúčom.",

        // Passkeys
        ["You can't have more passkeys. Delete one to add another."] = "Viac passkeys mať nemôžete. Ak chcete pridať ďalší, niektorý odstráňte.",
        ["The browser did not provide a passkey."] = "Prehliadač neposkytol passkey.",
        ["The passkey could not be added."] = "Passkey sa nepodarilo pridať.",
        ["The passkey was not found."] = "Passkey sa nenašiel.",
        ["The passkey was deleted."] = "Passkey je odstránený.",
        ["The passkey could not be deleted."] = "Passkey sa nepodarilo odstrániť.",
        ["Passkey name"] = "Názov passkey",
        ["The passkey was saved."] = "Passkey je uložený.",

        // External logins
        ["The external login was added."] = "Externé prihlásenie je pridané.",
        ["The external login was not added. It may belong to another account."] = "Externé prihlásenie sa nepodarilo pridať. Možno patrí k inému účtu.",
        ["The external login was removed."] = "Externé prihlásenie je odstránené.",
        ["The external login was not removed."] = "Externé prihlásenie sa nepodarilo odstrániť.",

        // Personal data
        ["Incorrect password."] = "Nesprávne heslo.",

        // Validation
        ["The {0} field is required."] = "Vyplňte pole {0}.",
        ["The {0} field is not a valid e-mail address."] = "Zadajte platnú e-mailovú adresu.",
        ["The {0} field is not a valid phone number."] = "Zadajte platné telefónne číslo.",
        ["The {0} must be {2} to {1} characters long."] = "Povolená dĺžka poľa {0}: {2} až {1} znakov.",
        ["The {0} can have at most {1} characters."] = "Maximálna dĺžka poľa {0}: {1} znakov.",
        ["The passwords do not match."] = "Heslá sa nezhodujú.",

        // Identity's errors
        ["Something went wrong. Please try again."] = "Niečo sa pokazilo. Skúste to znova.",
        ["Your account was changed in the meantime. Please try again."] = "Váš účet sa medzitým zmenil. Skúste to znova.",
        ["This login belongs to another account."] = "Toto prihlásenie patrí k inému účtu.",
        ["The username {0} can only contain letters or digits."] = "Používateľské meno {0} môže obsahovať iba písmená a číslice.",
        ["The email {0} is not valid."] = "E-mail {0} nie je platný.",
        ["The username {0} is already taken."] = "Používateľské meno {0} je už obsadené.",
        ["The email {0} is already taken."] = "E-mail {0} je už obsadený.",
        ["Your account already has a password."] = "Váš účet už má heslo.",
        ["The password must have at least {0} characters."] = "Minimálny počet znakov hesla: {0}.",
        ["The password must use at least {0} different characters."] = "Minimálny počet rôznych znakov v hesle: {0}.",
        ["The password must have a character that is not a letter or digit."] = "Heslo musí obsahovať znak, ktorý nie je písmeno ani číslica.",
        ["The password must have a digit."] = "Heslo musí obsahovať číslicu.",
        ["The password must have a lowercase letter."] = "Heslo musí obsahovať malé písmeno.",
        ["The password must have an uppercase letter."] = "Heslo musí obsahovať veľké písmeno.",

        // E-mails
        ["Please confirm the email address of your account."] = "Potvrďte, prosím, e-mailovú adresu svojho účtu.",
        ["Confirm email"] = "Potvrdiť e-mail",
        ["Please confirm that you want to use this email address for your account."] = "Potvrďte, prosím, že chcete pre svoj účet používať túto e-mailovú adresu.",
        ["Somebody asked to reset the password of your account."] = "Niekto požiadal o obnovenie hesla k vášmu účtu.",
        ["Choose a new password"] = "Nastaviť nové heslo",
        ["If this wasn't you, you can ignore this email."] = "Ak ste to neboli vy, tento e-mail môžete ignorovať.",
    };
}
