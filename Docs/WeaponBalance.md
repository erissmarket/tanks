# Artillery weapon balance

The production catalog uses Basic Shell as the unlimited fallback and gives each of the seven specialist weapons two rounds per tank per match. The catalog keeps its existing slot order. Values below are baseline damage before distance, cover, impact, shield, and armor modifiers.

| Weapon | Base damage | Splash radius | Crater radius | Best use | Trade-off |
| --- | ---: | ---: | ---: | --- | --- |
| Basic Shell | 25 | 2.15 | 0.90 | Repeatable shots at exposed tanks | No specialist advantage |
| Rocket Missile | 29 | 1.55 | 0.56 | Distant, exposed tank with a clear approach | Narrow splash, limited ammunition |
| Heavy Mortar | 37 | 2.65 | 1.89 | Close-to-medium shot over a rise or near a tank | Heavy drop and reduced reach |
| Railgun | 31 | 0.65 | 0.09 | Precise shot at an exposed, shielded tank | Straight path, narrow splash, little terrain damage |
| Floating Bomb | 25 | 3.25 | 0.46 | Broad splash beyond a ridge or around an uncertain aim point | Lower peak damage and shallow crater |
| Bouncy Shell | 28 | 1.80 | 0.76 | Bank shot over slopes or into a depression | Up to two bounces make its landing less predictable |
| Cluster Bomb | 11 per fragment | 1.45 per fragment | 0.58 per fragment | Covering multiple landing points | Four fragments spread the damage; a single fragment hits lightly |
| Digger Shell | 19 | 1.80 | 2.45 plus drill cuts | Cutting away cover or support near tracks | Weak direct hit against armor and shields |

Crater radius is blast radius multiplied by the weapon's terrain multiplier and the global 0.4 coefficient. Damage and terrain use independent overlap distances. Digger cuts before the final blast, while ordinary splash still evaluates cover before the crater it creates. Railgun bypasses 65% of current shield absorption on the incoming hit; armor still applies. Damage and crater events remain host authoritative in LAN. AI forecasts use the updated projectile profiles and weigh support damage, self-risk, and scarce ammunition.

Use local matches to compare close shots, ridge cover, shielded targets, bank angles, and slopes near lava. Treat these values as an initial pass until players have tested the different terrain themes and tank loadouts.
