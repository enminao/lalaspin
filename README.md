## Database

The database script is in the `SQL` folder of the project.

1. Open the `lalaspin` folder, then the `SQL` folder.
2. Open `lalaspinDB.sql` in your database tool and run it.
3. That's it, you're good to go.

Need help? Feel free to contact me.


# Lalaspin

A slot-machine game with a player portal and an admin panel. Players can register, log in and spin the reels. Admins can manage player accounts.

> **Disclaimer:** This is a demo / educational project. It does not handle real money. Please play responsibly.

## Quick flow

```
Start menu → Register → Log in & play → Back to start menu → "?" menu → Admin log in → Admin panel
```

## Getting started

```bash
git clone https://github.com/<your-username>/<repo-name>.git
```

<!-- TODO: add the requirements and the build / run steps for your project here -->

## How to use

### 1. Start menu

When the app opens you land on the **Player login** screen.

!<img width="1456" height="818" alt="image" src="https://github.com/user-attachments/assets/98de670d-9014-4d11-9138-527d0910b532" />

From here you can:

- Log in with an existing account
- Click **No account yet? Create one** to register
- Click the **?** button (top right) to open the help menu
- See the **Play responsibly** and **Top up with GCash** notices at the bottom

### 2. Register

Click **No account yet? Create one**. Sign-up has two steps.

**Step 1 of 2: Personal details**

| Field | Notes |
| --- | --- |
| First name | |
| Last name | |
| Age | |
| Contact number | The `+63` prefix is already filled in |

Click **Confirm** to continue, or **Go back** to return to the start menu.

!<img width="1456" height="818" alt="image" src="https://github.com/user-attachments/assets/328348cd-bb1b-4b3d-b643-209e4df7fe5a" />


**Step 2 of 2: Your account**

| Field | Notes |
| --- | --- |
| Username | Used to log in |
| Password | |
| Re-enter password | Must match the password above |

Click **Submit** to create your account, or **Go back** to edit your details.

!<img width="1456" height="818" alt="image" src="https://github.com/user-attachments/assets/faf6e37d-0e45-4b26-a3ee-9414e0bfd199" />


### 3. Sign in and play

Back on the start menu, enter your **username** and **password** and click **Log in**. The slot game opens.

!<img width="1456" height="818" alt="image" src="https://github.com/user-attachments/assets/1ccee634-20cc-4384-b682-91f2a9ee62f9" />


The top of the screen shows your **Balance**, the result of your last spin (for example *No win*) and your current **Bet**.

| Control | What it does |
| --- | --- |
| ☰ Menu | Opens the in-game menu |
| **Buy Bonus** | Buys a bonus round |
| **−** / **+** | Lowers / raises your bet |
| Large spin button | Spins the reels |
| ⚡ | Turbo spin |
| Autoplay button | Spins automatically |

To play: set your bet with **−** and **+**, then press the spin button.

### 4. Go back to the start menu

When you are done playing, use the in-game menu (☰) to return to the start menu.

### 5. Open the "?" menu

Click the **?** button in the top-right corner of the start menu.

!<img width="1456" height="818" alt="image" src="https://github.com/user-attachments/assets/635a2296-960e-448a-8338-5a644154e584" />


| Option | What it does |
| --- | --- |
| **About** | Information about the app |
| **Terms of use** | Terms and conditions |
| **Admin log in** | Opens the admin login screen |
| **Exit application** | Closes the app |

### 6. Admin log in

Choose **Admin log in** from the "?" menu and enter the default admin credentials:

| Username | Password |
| --- | --- |
| `admin` | `admin123` |

Click **Login**, or **Go back** to return to the start menu.

!<img width="1456" height="819" alt="image" src="https://github.com/user-attachments/assets/1e26a6bf-2b6b-4405-9e7f-97ec69d0d04f" />


> These are the default demo credentials. Change them before sharing or deploying your own copy.

### 7. Admin panel

After logging in you see the **Players** list.

!<img width="1456" height="819" alt="image" src="https://github.com/user-attachments/assets/ccaee6b9-7a0c-476a-9b8b-8135b7182f50" />


- **Search** by name, username or Id, and use **Filter** to narrow the list
- The counter in the top right shows the total number of users
- Each player card shows name, Id, username, password, age, contact number, balance and the date the account was created

Open a player's action menu to:

| Action | What it does |
| --- | --- |
| **View history** | Shows the player's history |
| **Edit balance** | Changes the player's balance |
| **Edit details** | Edits the player's personal details |
| **Reset password** | Sets a new password for the player |
| **Delete player** | Removes the player's account |

Click **Back** (bottom right) to leave the admin panel.
