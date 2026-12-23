import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';

import { AuthService } from './auth.service';

export const trainerGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);

  return auth.loadCurrentUser().pipe(
    map(user => {
      if (!user) {
        return router.createUrlTree(['/login']);
      }
      if (user.roles.includes('Trainer')) {
        return true;
      }
      if (user.roles.includes('Admin')) {
        return router.createUrlTree(['/admin']);
      }
      if (user.roles.includes('Receptionist')) {
        return router.createUrlTree(['/reception']);
      }
      return router.createUrlTree(['/login']);
    })
  );
};
