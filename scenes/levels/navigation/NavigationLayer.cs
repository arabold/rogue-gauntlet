/// <summary>
/// Which of a world's grids a monster navigates. Walkers keep to the ground; flyers cross pits, water and solids lower
/// than <see cref="ClearanceGrid.AirClearanceHeight"/>, but never walls, shut doors or tall props. Phasing walkers (ghosts)
/// keep to the ground but drift through shut doors: they share the ground grid with every gate open.
/// </summary>
public enum NavigationLayer
{
	Ground,
	Air,
	Phasing,
}
