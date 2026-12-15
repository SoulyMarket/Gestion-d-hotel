# Hôtel Azur : application de réservation d'hôtel

Projet scolaire en C# / .NET 10 : un **back-office de bureau (WinUI 3)** pour le personnel et un **site web (ASP.NET Core MVC)** pour les clients, qui partagent la même base MySQL `hotel_booking`.

| Projet | Rôle |
|---|---|
| `HotelBooking.Core` | Bibliothèque : modèles, `DbContext` EF Core, migrations, services métier (authentification, réservations, paiements, e-mail, PDF, QR code, import/export), logs |
| `HotelBooking.Admin` | Back-office WinUI 3 (administrateurs et employés) |
| `HotelBooking.Web` | Site web client ASP.NET Core MVC (Razor, Tailwind CSS, Alpine.js) |

## Prérequis

- **.NET SDK 10** (LTS) : `dotnet --version`
- **Windows 10/11** (le back-office WinUI 3 ne tourne que sous Windows)
- **MySQL 8** ou **MariaDB** (par exemple via XAMPP) démarré sur `localhost:3306`
- *Facultatif* : **Node.js** uniquement si vous modifiez le style du site (le CSS compilé est déjà dans le dépôt)

## Installation

### 1. Créer la base de données

Dans MySQL (phpMyAdmin, ligne de commande, etc.) :

```sql
CREATE DATABASE hotel_booking CHARACTER SET utf8mb4;
```

Les **tables et le compte administrateur** sont créés automatiquement au premier lancement de l'une des deux applications (migrations EF Core appliquées au démarrage).

### 2. Configurer la connexion (sans mettre de mot de passe dans le code)

`appsettings.json` ne contient qu'un mot de passe fictif. Le vrai mot de passe se met dans les **user-secrets**. Les trois projets partagent le même identifiant de secrets : une seule commande suffit pour le site et le back-office.

```powershell
dotnet user-secrets set "ConnectionStrings:HotelBooking" "Server=localhost;Port=3306;Database=hotel_booking;User=root;Password=VOTRE_MOT_DE_PASSE;CharSet=utf8mb4" --project HotelBooking.Core
```

> XAMPP : l'utilisateur `root` n'a en général **pas de mot de passe** → `Password=;`

**MariaDB (XAMPP) :** indiquez aussi la version du serveur (visible dans phpMyAdmin) :



```powershell
dotnet user-secrets set "Database:ServerVersion" "10.4.32-mariadb" --project HotelBooking.Core
```

Pour MySQL 8, la valeur par défaut (`8.0.36-mysql`) convient.

### 3. (Facultatif) Envoi réel des emails

Tant que `Smtp:Host` est vide, les e-mails sont **simulés** : le message (sujet, destinataire, pièces jointes) est écrit dans le fichier de logs, et tout le reste fonctionne. Pour un vrai envoi (exemple Gmail avec un *mot de passe d'application*) :

```powershell
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com" --project HotelBooking.Core
dotnet user-secrets set "Smtp:Port" "587" --project HotelBooking.Core
dotnet user-secrets set "Smtp:User" "votre.adresse@gmail.com" --project HotelBooking.Core
dotnet user-secrets set "Smtp:Password" "MOT_DE_PASSE_D_APPLICATION" --project HotelBooking.Core
dotnet user-secrets set "Smtp:FromAddress" "votre.adresse@gmail.com" --project HotelBooking.Core
```

(`UseSsl` = `false` pour le port 587 en STARTTLS, `true` pour le port 465.)

## Lancer les applications

```powershell
# Site web client  →  http://localhost:5247
dotnet run --project HotelBooking.Web

# Back-office WinUI 3
dotnet run --project HotelBooking.Admin
```

Le back-office est une application « non empaquetée » : l'exécutable se trouve aussi dans `HotelBooking.Admin\bin\Debug\net10.0-windows10.0.26100.0\win-x64\HotelBooking.Admin.exe`.

## Compte administrateur par défaut

| Rôle | E-mail | Mot de passe | Où se connecter |
|---|---|---|---|
| **Administrateur** | `admin@hotel.com` | `Admin@123` | Back-office |

C'est le **seul** compte créé automatiquement : la base démarre vide, sans données de démonstration. Changez ce mot de passe avant toute utilisation réelle (back-office → Employés → modifier).

Pour commencer à utiliser l'application, dans cet ordre :

1. Back-office → **Types de chambre** : créez au moins un type (nom, tarif, capacité, photo).
2. Back-office → **Chambres** : ajoutez des chambres de ce type.
3. Back-office → **Employés** : créez les comptes du personnel si besoin.
4. Les **clients** créent eux-mêmes leur compte sur le site (`/compte/inscription`) ou sont ajoutés par le personnel (Clients).

## Fonctionnalités

**Back-office (WinUI 3)** : connexion par rôle · employés, clients, types de chambre (photos et tarifs), chambres et disponibilité par dates · réservations (création, modification, statuts En attente / Confirmée / Annulée / Terminée, **anti double-réservation**) · paiements liés aux réservations · bon PDF avec QR code et e-mail de confirmation · tableau de bord (occupation, chiffre d'affaires, réservations par mois, arrivées du jour, impayés) · import / export Excel et CSV · thème clair / sombre. Toutes les listes ont recherche, filtres, tri par colonne et pagination.

**Site web** : inscription / connexion · recherche par dates, personnes et type · fiche chambre avec prix en direct · réservation · e-mail de confirmation avec le bon PDF · « Mes réservations » (recherche, filtres, pagination, nouveau téléchargement du PDF, annulation) · responsive et accessible.

### Règle anti double-réservation

Une chambre ne peut pas être réservée deux fois sur des dates qui se chevauchent. Deux séjours se chevauchent si `arrivée1 < départ2` **et** `départ1 > arrivée2` : le jour de départ reste donc libre pour un nouvel arrivant. Seules les réservations *En attente* et *Confirmées* bloquent la chambre. La vérification est faite dans `BookingService` à l'intérieur d'une transaction `Serializable`, et les deux applications passent par ce même service.

## Logs

Serilog écrit un fichier par jour : `HotelBooking.Web/logs/web-AAAAMMJJ.log` et `HotelBooking.Admin/bin/.../logs/admin-AAAAMMJJ.log` (14 jours conservés).

## Développement

```powershell
# Style du site (Tailwind CSS v4) : le CSS compilé est versionné, à régénérer après modification des vues
cd HotelBooking.Web
npm install
npm run build:css      # ou : npm run watch:css

# Nouvelle migration après modification des modèles (outil : dotnet tool install --global dotnet-ef --version 9.*)
dotnet ef migrations add NomDeLaMigration --project HotelBooking.Core --output-dir Migrations
```

Remarques techniques :

- **EF Core 9 sur .NET 10** : le fournisseur Pomelo (MySQL) ne prend pas encore en charge EF Core 10, d'où cette version.
- Authentification : mots de passe hachés avec **BCrypt**, cookies côté site, rôles `Admin` / `Employee` / `Client` (même table `Users`).
- Les e-mails sont envoyés **en arrière-plan** (MailKit) : une panne SMTP est écrite dans les logs sans bloquer l'utilisateur.
- Les polices (Playfair Display, Karla) sont embarquées dans les deux applications : aucune requête vers des CDN.
- Photographies de la page d'accueil du site : Unsplash.

## Schéma de la base (ER)

```mermaid
erDiagram
    USERS ||--o{ BOOKINGS : "réserve"
    ROOM_TYPES ||--o{ ROOMS : "catégorise"
    ROOMS ||--o{ BOOKINGS : "est réservée"
    BOOKINGS ||--o{ PAYMENTS : "est réglée par"

    USERS {
        int Id PK
        string FullName
        string Email UK
        string PasswordHash
        string Phone
        string Address
        string Role "Admin | Employee | Client"
        bool IsActive
        datetime CreatedAt
    }
    ROOM_TYPES {
        int Id PK
        string Name
        string Description
        decimal PricePerNight
        int Capacity
        string Amenities
        blob ImageData
        string ImageContentType
    }
    ROOMS {
        int Id PK
        string Number UK
        int Floor
        int RoomTypeId FK
        bool IsAvailable
        string Notes
    }
    BOOKINGS {
        int Id PK
        string Reference UK
        int ClientId FK
        int RoomId FK
        date CheckIn
        date CheckOut
        int Guests
        string Status "Pending | Confirmed | Cancelled | CheckedOut"
        decimal TotalPrice
        string Notes
        datetime CreatedAt
    }
    PAYMENTS {
        int Id PK
        int BookingId FK
        decimal Amount
        string Method "Cash | Card | Transfer"
        datetime PaidAt
        string Note
    }
```
