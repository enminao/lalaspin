    using System;

    namespace lalaspin
    {
        // The game math. This is part of frmMain, it only lives in its own file to keep frmMain.cs shorter.
        //
        // How a spin works: the result is decided first, then a grid is built that shows exactly that
        // result. This lets every symbol win at the rate set below, and keeps the return to player at about 90.7%.
        //
        // Return to player (RTP), worked out:
        //   symbols 1-9 in the normal game ........ 86.30%
        //   scatter feature (free spins + wheel) ..  4.38%   (3 gloves chance 0.21% * about 10.1 free spins
        //                                                     * 0.8630 return per spin * 2.39 average wheel multiplier)
        //   total ................................. about 90.68%  (the house keeps about 9.3%)
        // If you change WinChance, the paytable or the wheel weights, work this out again.
        public partial class frmMain
        {
            // Chance, out of 10000 spins, that a spin pays each symbol.
            // Index 0 = symbol 1 (J) ... index 8 = symbol 9 (ship wheel), index 9 = scatter (glove).
            // The scatter number is the chance that exactly 3 gloves land. That starts the free spins
            // (and during the free spins it adds more spins). Gloves pay nothing by themselves.
            // Spins that match none of these have no win. Bigger number = that symbol wins more often.
            private static readonly int[] WinChance = { 1241, 963, 770, 626, 481, 366, 270, 193, 125, 21 };

            // When a symbol wins, how often each win size happens, in percent: 8-9, 10-11 and 12+ symbols.
            // Lower the last number (big wins) to make the game pay back less, raise it to pay back more.
            private static readonly int[] TierChance = { 72, 21, 7 };

            // How often each symbol is used to fill the rest of the grid (index 9 = scatter).
            // These fillers never create a win: no other symbol gets more than 7 slots
            // and there are never more than 2 gloves unless the gloves are the winner (always exactly 3).
            private static readonly int[] FillerWeights = { 10, 10, 10, 10, 10, 10, 10, 10, 10, 2 };

            // Fills the grid for the next spin. Use FillGrid(false) for a grid that cannot win.
            private void FillGrid(bool allowWin = true)
            {
                // 1. decide which symbol wins this spin, 0 = no win
                int winner = 0;
                if (allowWin)
                {
                    int roll = rng.Next(10000);
                    for (int i = 0; i < WinChance.Length; i++)
                    {
                        if (roll < WinChance[i])
                        {
                            winner = i + 1;
                            break;
                        }
                        roll -= WinChance[i];
                    }
                }

                // 2. decide how many of the winning symbol are on the grid
                int count = 0;
                if (winner == Scatter)
                {
                    count = 3; // always exactly 3 gloves
                }
                else if (winner > 0)
                {
                    int tier = PickIndex(TierChance);
                    count = tier == 0 ? rng.Next(8, 10)       // 8 or 9
                          : tier == 1 ? rng.Next(10, 12)      // 10 or 11
                          : rng.Next(12, 15);                 // 12 to 14
                }

                // 3. shuffle the slot positions, put the winning symbol in the first ones
                //    and fill every other slot with a filler symbol
                int[] spots = new int[Rows * Cols];
                for (int i = 0; i < spots.Length; i++) spots[i] = i;
                for (int i = spots.Length - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    int temp = spots[i];
                    spots[i] = spots[j];
                    spots[j] = temp;
                }

                int[] used = new int[Scatter + 1]; // how many of each symbol are on the grid so far
                for (int k = 0; k < spots.Length; k++)
                {
                    int symbol = k < count ? winner : RandomFiller(winner, used);
                    used[symbol]++;
                    grid[spots[k] / Cols, spots[k] % Cols] = symbol;
                }
            }

            // Picks a position in the list, a bigger number is picked more often.
            private int PickIndex(int[] chances)
            {
                int total = 0;
                foreach (int c in chances) total += c;

                int roll = rng.Next(total);
                for (int i = 0; i < chances.Length; i++)
                {
                    if (roll < chances[i]) return i;
                    roll -= chances[i];
                }
                return 0;
            }

            // A filler symbol that cannot make a win by accident.
            private int RandomFiller(int winner, int[] used)
            {
                int[] weights = new int[Scatter]; // index 0 = symbol 1
                for (int s = 1; s <= Scatter; s++)
                {
                    int max = s == Scatter ? 2 : 7; // 2 gloves at most, so 3 gloves never happen by accident
                    weights[s - 1] = (s == winner || used[s] >= max) ? 0 : FillerWeights[s - 1];
                }
                return PickIndex(weights) + 1;
            }
        }
    }