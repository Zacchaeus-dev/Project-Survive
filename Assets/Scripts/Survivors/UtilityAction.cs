/// One thing the survivor can decide to do. Add new behaviors by subclassing.
public abstract class UtilityAction
{
    protected readonly SurvivorBrain brain;
    protected UtilityAction(SurvivorBrain brain) { this.brain = brain; }

    public abstract string Name { get; }
    /// 0 = don't want to, 1 = need to do this NOW.
    public abstract float Score();
    /// True for low-priority actions (wandering, idling) that anything more important can interrupt freely.
    public virtual bool Interruptible => false;
    public virtual void Enter() { }
    /// Return true when finished.
    public abstract bool Tick(float dt);
    public virtual void Exit() { }
}