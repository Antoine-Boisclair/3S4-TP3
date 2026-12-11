# Rapport TP3 de Cybersec Boisclair Antoine

## Repérage de la base de données locale

En surveillant les accès fichiers de `consoleApp.exe` avec **Process Monitor** pendant son exécution, on voit l'application créer et écrire dans un fichier `cyber.db` dans `C:\Users\AntoineB\data\data\` :

![Process Monitor montrant la création de cyber.db](Screenshots/ProcessMonitor.png)

![Dossier data\data trouvé dans l'explorateur Windows](Screenshots/DB.png)

**Démarche suivie** :
1. Lancer `consoleApp.exe`, choisir **"Les premiers ministres"**.
2. Fermer l'application.
3. Copier `cyber.db` dans `Preuves\cyber-fuites.db` : c'est la **BD fuitée**, utilisée seule pour les prochaines attaques.

![BD fuitée ouverte dans DB Browser for SQLite](Screenshots/DBOuverte.png)

On y voit les 6 comptes des premiers ministres, plus un compte **"test"** que j'ai ajouté (via l'application, avant de recopier la BD) avec un NAS connu (`123123123`) pour pouvoir valider mes méthodes de craquage de bout en bout.

---

## Attaque 1 : BD fuitée et mots de passe

### Observation

La colonne `motDePasse` de la BD fuitée contient une chaîne hexadécimale de 32 caractères pour chaque compte — la signature d'un hash **MD5**, visible sur la capture ci-dessus (`0BD305D28E7A3E73944174DBD04E43A3` pour Justin Trudeau, etc.).

### Pourquoi c'est craquable

MD5 est un hachage **rapide** (conçu pour l'intégrité de fichiers, pas pour les mots de passe) et **sans sel** : aucune donnée aléatoire n'est combinée au mot de passe avant le hachage. N'importe qui peut interroger un service comme [crackstation.net](https://crackstation.net/).

### Étapes de l'attaque

1. Copier le hash de la colonne `motDePasse` (ex. celui de Justin Trudeau : `0BD305D28E7A3E73944174DBD04E43A3`).
2. Le coller sur crackstation.net et lancer "Crack Hashes".

![CrackStation retrouve le mot de passe à partir du hash MD5](Screenshots/CrackStation.png)

Le mot de passe **`Passw0rd1!`** est retrouvé instantanément, uniquement à partir du hash extrait de la BD fuitée.

### Correctif implanté

Remplacement de MD5 par **bcrypt** dans `DonneesSecurite.cs` :

```csharp
public static string HacherLeMotDePasse(string input)
{
    return BCrypt.Net.BCrypt.HashPassword(input, workFactor: 12);
}

public static bool VerifierLeMotDePasse(string motDePasse, string hache)
{
    return BCrypt.Net.BCrypt.Verify(motDePasse, hache);
}
```

bcrypt intègre **un sel aléatoire différent par mot de passe** directement dans le hash stocké, et son facteur de travail rend chaque tentative de craquage volontairement lente, ce qui rend une attaque par force brute hors ligne des milliers de fois plus coûteuse.

**Commit** : `https://github.com/Antoine-Boisclair/3S4-TP3/commit/0e54d0ef5dac31af8fbfa53298e7d639e0c39867` — *"FCT : Fix Hachage"*

### Preuve que l'attaque ne fonctionne plus

Après le correctif, j'ai créé un nouveau compte de test et vérifié le contenu de `cyber.db` :

![Table MUtilisateur après le correctif, hash au format bcrypt](Screenshots/FIX/FIXHachage.png)

La colonne `motDePasse` contient maintenant des hash au format de bcrypt, complètement différent d'un MD5. Ce format n'est pas une table arc-en-ciel précalculable comme MD5 : soumettre un de ces hash à crackstation.net ne retourne aucun résultat. De plus, deux comptes créés avec le même mot de passe produiraient des hash **différents** (sel aléatoire intégré), contrairement à MD5 où le même mot de passe donne toujours le même hash.

---

## Attaque 2 : BD fuitée et chiffrement

### Observation

La colonne `nas` de la BD fuitée contient du texte illisible mais composé uniquement de lettres minuscules dans un intervalle restreint (`` ` ``, `b`, `d`, `f`, `h`, `j`, `l`, `n`, `p`, `r` — voir la capture `DBOuverte.png` plus haut).

### Stratégie de craquage (Code de César)

Le "chiffrement" n'est pas un décalage (addition) comme le code de César classique, mais une transformation tout aussi simple : une **multiplication fixe du code** (`caractère × 2`). La stratégie de craquage reste la même que pour un César : comme on essaie les 25 décalages possibles jusqu'à obtenir un texte lisible, on essaie ici les petits multiplicateurs possibles jusqu'à ce que le résultat redonne systématiquement des chiffres ASCII valides (0-9). Une fois le bon multiplicateur trouvé (2), on obtient une table de substitution fixe :

| Chiffre clair | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
|---|---|---|---|---|---|---|---|---|---|---|
| Caractère chiffré | `` ` `` | `b` | `d` | `f` | `h` | `j` | `l` | `n` | `p` | `r` |

Concrètement, multiplier le code ASCII par 2 équivaut à **décaler tous les bits de l'octet d'un cran vers la gauche** ; diviser par 2 équivaut à les décaler d'un cran vers la **droite**. J'ai donc automatisé le déchiffrement avec **CyberChef** (opération "Bit Shift Right", Amount = 1, Logical shift), appliquée directement sur le texte chiffré copié depuis la BD fuitée :

![CyberChef déchiffre bdfbdfbdf en 123123123](Screenshots/CyberChef.png)

### Validation de la méthode

Pour confirmer la méthode de bout en bout, j'ai créé un compte de test avec un NAS connu (`123123123`) :

![Création du compte de test avec NAS connu](Screenshots/CreationCompte.png)

Le NAS chiffré obtenu dans la BD (`bdfbdfbdf`, visible dans `DBOuverte.png`) correspond exactement au résultat attendu de `123123123 × 2` caractère par caractère, et CyberChef le redéchiffre correctement en `123123123`. Tous les NAS des premiers ministres ont été retrouvés de la même façon.

### Correctif implanté

Remplacement du « chiffrement » `c × 2` par **AES-256-CBC**, avec un **IV aléatoire et différent pour chaque valeur chiffrée**, stocké en clair avec le texte chiffré, et une **clé non codée en dur** :

```csharp
public static string Encrypter(string input)
{
    byte[] cle = GestionnaireCle.ObtenirCle();
    using var aes = Aes.Create();
    aes.Key = cle;
    aes.GenerateIV();
    using var encryptor = aes.CreateEncryptor();
    byte[] plainBytes = Encoding.UTF8.GetBytes(input);
    byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
    byte[] resultat = new byte[aes.IV.Length + cipherBytes.Length];
    Buffer.BlockCopy(aes.IV, 0, resultat, 0, aes.IV.Length);
    Buffer.BlockCopy(cipherBytes, 0, resultat, aes.IV.Length, cipherBytes.Length);
    return Convert.ToBase64String(resultat);
}
```

### Où est stockée la clé, et pourquoi

La clé AES-256 est stockée dans un fichier **`aes.key`**, dans le même dossier que la base de données locale :

- **Jamais codée en dur dans le code source** : elle n'est donc jamais poussée sur GitHub avec le dépôt (le dossier `data/` est dans `.gitignore`).
- **Jamais au même endroit que la BD fuitée** : si un attaquant ne récupère que `cyber.db` (le scénario de ce TP), il n'a pas la clé et ne peut rien déchiffrer.
- Générée **automatiquement au premier lancement** sur chaque poste, donc aucune configuration manuelle requise.

**Commit** : `https://github.com/Antoine-Boisclair/3S4-TP3/commit/1e3f506135f39bbb214db7eba44708171e76023a` — *"FCT : Fix Chiffrement"*

### Preuve que l'attaque ne fonctionne plus

![Table MUtilisateur après le correctif, NAS en Base64](Screenshots/FIX/FIXChiffrement.png)

La colonne `nas` ne contient plus que du texte Base64 (IV + texte chiffré AES), beaucoup plus long et sans aucun motif répétitif : essayer "Bit Shift Right" dans CyberChef sur ces valeurs ne redonne plus des chiffres valides. De plus, deux comptes avec le **même** NAS produisent maintenant des valeurs chiffrées **différentes** (IV aléatoire à chaque chiffrement), ce qui élimine toute analyse de motifs répétés comme celle qui a permis de casser l'ancien schéma.

---

## Attaque 3 : Injection SQL

### Étapes de l'attaque

1. Lancer `consoleApp.exe` (version originale), choisir **"Créer un compte"**.
2. Dans le champ **Nom**, entrer :
   ```
   x', 'y', 'z'); DROP TABLE MAnneeRevenu; --
   ```

![Saisie du payload dans le champ Nom](Screenshots/Injection.png)

Le SQL réellement exécuté devient deux instructions : l'`INSERT` prévu, puis un `DROP TABLE MAnneeRevenu` — une commande SQL totalement arbitraire qui n'a rien à voir avec la création de compte.

3. Ouvrir `cyber.db` dans DB Browser for SQLite :

![Une seule table restante après l'injection](Screenshots/InjectionSuite.png)

La table `MAnneeRevenu` a bel et bien disparu — il ne reste que `MUtilisateur`, preuve qu'une commande SQL arbitraire s'est exécutée via le simple champ "Nom".

### Correctif implanté

Toutes les requêtes construites par concaténation dans `DonneesAcces.cs` (`BDCreerUtilisateur`, `BDUtilisateurParSonNom`, `BDRevenusPour`) sont remplacées par des **requêtes paramétrées** :

```csharp
sqlite_cmd.CommandText = "INSERT INTO MUtilisateur (nom, motDePasse, nas) VALUES(@nom, @motDePasse, @nas); ";
sqlite_cmd.Parameters.AddWithValue("@nom", compte.Nom);
sqlite_cmd.Parameters.AddWithValue("@motDePasse", DonneesSecurite.HacherLeMotDePasse(compte.MotDePasse));
sqlite_cmd.Parameters.AddWithValue("@nas", DonneesSecurite.Encrypter(compte.NAS));
```

Avec `@nom` + `Parameters.AddWithValue`, SQLite traite la valeur saisie comme une **donnée**, jamais comme du code SQL.

**Commit** : `https://github.com/Antoine-Boisclair/3S4-TP3/commit/432ea52b80a51eb45d5bdfcb5f5bf1c684f82189` — *"FCT : Fix Injection"*

### Preuve que l'attaque ne fonctionne plus

En répétant exactement le même payload sur la version corrigée :

![Le compte est créé avec le nom littéral contenant le payload](Screenshots/FIX/TestFixSQL.png)

![Les deux tables existent toujours après l'injection](Screenshots/FIX/FIXInjection.png)

Le compte créé a pour **nom littéral** `x', 'y', 'z'); DROP TABLE MAnneeRevenu; --` (une seule ligne dans `MUtilisateur`), et les **deux tables** (`MUtilisateur` et `MAnneeRevenu`) existent toujours intactes — l'injection n'a plus aucun effet.

---
