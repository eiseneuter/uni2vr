namespace GUVR
{
    sealed class ContactEdge
    {
        const float ReleaseTime = .10f;
        const float Cooldown = .28f;
        bool armed;
        float clearSince = -1;
        float nextPulse;

        public void Reset()
        {
            armed = false;
            clearSince = -1;
        }

        public bool Sample(bool touching, float now)
        {
            if (!touching)
            {
                if (clearSince < 0) clearSince = now;
                if (now - clearSince >= ReleaseTime) armed = true;
                return false;
            }

            clearSince = -1;
            if (!armed) return false;
            armed = false;
            if (now < nextPulse) return false;
            nextPulse = now + Cooldown;
            return true;
        }
    }
}
