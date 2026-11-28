import { Component, OnInit, inject, signal } from '@angular/core';

import { MembershipPackage } from './membership-package';
import { MembershipPackageService } from './membership-package.service';

@Component({
  selector: 'app-membership-package-list',
  templateUrl: './membership-package-list.html'
})
export class MembershipPackageList implements OnInit {
  private service = inject(MembershipPackageService);

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

  ngOnInit() {
    this.service.getActive().subscribe({
      next: packages => {
        this.packages.set(packages);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load the packages. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
